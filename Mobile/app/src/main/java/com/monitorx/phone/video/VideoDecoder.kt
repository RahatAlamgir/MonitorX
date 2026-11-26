package com.monitorx.phone.video

import android.media.MediaCodec
import android.media.MediaFormat
import android.os.Build
import android.os.Process
import android.view.Surface
import java.nio.ByteBuffer
import java.util.concurrent.ArrayBlockingQueue
import java.util.concurrent.TimeUnit
import java.util.concurrent.atomic.AtomicInteger
import java.util.concurrent.atomic.AtomicLong

/**
 * Hardware H.264 decoder that renders straight to a Surface with the lowest latency it can:
 * small input queue, frames rendered the moment they are decoded, and when the phone falls behind
 * it drops frames and waits for the next keyframe instead of building a delay.
 */
class VideoDecoder(
    private val surface: Surface,
    private val width: Int,
    private val height: Int,
    private val fps: Int,
    private val sps: ByteArray,
    private val pps: ByteArray,
    private val onFirstFrame: () -> Unit,
) {
    private class Packet(val data: ByteArray, val ptsUs: Long)

    private val queue = ArrayBlockingQueue<Packet>(6)
    @Volatile private var running = false
    @Volatile private var needKeyFrame = true
    private var codec: MediaCodec? = null
    private var thread: Thread? = null

    private val rendered = AtomicInteger()
    private val decodeNanos = AtomicLong()
    private val dropped = AtomicInteger()
    private var lastStatsAt = System.nanoTime()

    fun start() {
        fun makeFormat(vendorKeys: Boolean) = MediaFormat.createVideoFormat(MediaFormat.MIMETYPE_VIDEO_AVC, width, height).apply {
            setByteBuffer("csd-0", ByteBuffer.wrap(sps))
            setByteBuffer("csd-1", ByteBuffer.wrap(pps))
            setInteger(MediaFormat.KEY_PRIORITY, 0) // real-time
            setInteger(MediaFormat.KEY_OPERATING_RATE, fps) // run the decoder at full clock for this frame rate
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) setInteger(MediaFormat.KEY_LOW_LATENCY, 1)
            if (vendorKeys) {
                // Chip-specific "don't buffer frames" switches (Qualcomm and MediaTek). Other chips ignore them.
                setInteger("vendor.qti-ext-dec-low-latency.enable", 1)
                setInteger("vendor.rtc-ext-dec-low-latency.enable", 1)
            }
        }

        // Try with the vendor switches; if this phone's decoder rejects them, retry without.
        var c = MediaCodec.createDecoderByType(MediaFormat.MIMETYPE_VIDEO_AVC)
        try {
            c.configure(makeFormat(true), surface, null, 0)
        } catch (_: Exception) {
            try { c.release() } catch (_: Exception) {}
            c = MediaCodec.createDecoderByType(MediaFormat.MIMETYPE_VIDEO_AVC)
            c.configure(makeFormat(false), surface, null, 0)
        }
        c.start()
        codec = c

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            try { surface.setFrameRate(fps.toFloat(), Surface.FRAME_RATE_COMPATIBILITY_DEFAULT) } catch (_: Exception) {}
        }

        running = true
        thread = Thread({ decodeLoop(c) }, "monitorx-decode").also { it.start() }
    }

    /** Called from the network thread. Copies the frame; never blocks. */
    fun offer(isKeyFrame: Boolean, ptsUs: Long, data: ByteArray, offset: Int, length: Int) {
        if (needKeyFrame && !isKeyFrame) { dropped.incrementAndGet(); return }
        if (isKeyFrame) needKeyFrame = false

        val packet = Packet(data.copyOfRange(offset, offset + length), ptsUs)
        if (!queue.offer(packet)) {
            // Falling behind: throw away the backlog and resume at the next keyframe.
            dropped.incrementAndGet()
            queue.clear()
            if (isKeyFrame) queue.offer(packet) else needKeyFrame = true
        }
    }

    private fun decodeLoop(c: MediaCodec) {
        Process.setThreadPriority(Process.THREAD_PRIORITY_URGENT_DISPLAY)
        val info = MediaCodec.BufferInfo()
        val queuedAt = HashMap<Long, Long>()
        var firstFrame = true

        try {
            while (running) {
                val packet = queue.poll(2, TimeUnit.MILLISECONDS)
                if (packet != null) {
                    val index = c.dequeueInputBuffer(5_000)
                    if (index >= 0) {
                        c.getInputBuffer(index)?.let { buf ->
                            buf.clear()
                            buf.put(packet.data)
                            c.queueInputBuffer(index, 0, packet.data.size, packet.ptsUs, 0)
                        }
                        if (queuedAt.size > 64) queuedAt.clear()
                        queuedAt[packet.ptsUs] = System.nanoTime()
                    } else {
                        dropped.incrementAndGet()
                        needKeyFrame = true
                    }
                }

                // Wait a few ms for output only while frames are in flight.
                var timeout = if (queuedAt.isNotEmpty()) 4_000L else 0L
                while (running) {
                    val out = c.dequeueOutputBuffer(info, timeout)
                    if (out >= 0) {
                        queuedAt.remove(info.presentationTimeUs)?.let { decodeNanos.addAndGet(System.nanoTime() - it) }
                        c.releaseOutputBuffer(out, true) // render now
                        rendered.incrementAndGet()
                        if (firstFrame) { firstFrame = false; onFirstFrame() }
                        timeout = 0
                    } else if (out == MediaCodec.INFO_TRY_AGAIN_LATER) {
                        break
                    } // format/buffer changes: just loop again
                }
            }
        } catch (_: Exception) {
            // codec was stopped or the surface went away
        }
    }

    data class Stats(val fps: Int, val decodeMs: Int, val dropped: Int)

    /** Frames per second and average decode time since the last call. */
    fun takeStats(): Stats {
        val now = System.nanoTime()
        val seconds = ((now - lastStatsAt) / 1e9).coerceAtLeast(0.001)
        lastStatsAt = now
        val frames = rendered.getAndSet(0)
        val avgMs = if (frames > 0) (decodeNanos.getAndSet(0) / frames / 1_000_000L).toInt() else 0
        return Stats((frames / seconds).toInt(), avgMs, dropped.get())
    }

    fun stop() {
        running = false
        try { thread?.join(500) } catch (_: InterruptedException) {}
        try { codec?.stop() } catch (_: Exception) {}
        try { codec?.release() } catch (_: Exception) {}
        codec = null
        queue.clear()
    }
}

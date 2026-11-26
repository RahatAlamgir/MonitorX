package com.monitorx.phone.video

import android.view.Surface
import com.monitorx.phone.net.Link
import com.monitorx.phone.net.StreamConfig
import com.monitorx.phone.util.AnnexB

/**
 * Connects the network stream to a decoder. Starts decoding at the first keyframe that carries
 * SPS/PPS, and rebuilds the decoder when the PC changes the video size.
 * Callbacks come from the network thread.
 */
class DisplayController(
    private val onFirstFrame: () -> Unit,
    private val onVideoSize: (width: Int, height: Int) -> Unit,
    private val onStreamOn: (Boolean) -> Unit,
) : Link.Listener {
    private var surface: Surface? = null
    private var config: StreamConfig? = null
    private var decoder: VideoDecoder? = null

    @Synchronized
    fun setSurface(s: Surface?) {
        surface = s
        if (s == null) stopDecoder()
    }

    @Synchronized
    override fun onConfig(config: StreamConfig) {
        val old = this.config
        val sizeChanged = old == null || old.width != config.width || old.height != config.height || old.fps != config.fps
        this.config = config
        if (!config.streamOn || sizeChanged) stopDecoder()
        onStreamOn(config.streamOn)
        if (config.streamOn && config.width > 0) onVideoSize(config.width, config.height)
    }

    @Synchronized
    override fun onVideo(flags: Int, ptsUs: Long, data: ByteArray, offset: Int, length: Int) {
        val cfg = config ?: return
        if (!cfg.streamOn) return
        val key = flags and 1 != 0

        var d = decoder
        if (d == null) {
            val s = surface ?: return
            if (!key || flags and 2 == 0) return // wait for a keyframe with SPS/PPS
            val (sps, pps) = AnnexB.findParams(data, offset, length) ?: return
            d = try {
                VideoDecoder(s, cfg.width, cfg.height, cfg.fps, sps, pps, onFirstFrame).also { it.start() }
            } catch (_: Exception) {
                return
            }
            decoder = d
        }
        d.offer(key, ptsUs, data, offset, length)
    }

    @Synchronized
    fun stats(): VideoDecoder.Stats? = decoder?.takeStats()

    @Synchronized
    fun stopDecoder() {
        decoder?.stop()
        decoder = null
    }
}

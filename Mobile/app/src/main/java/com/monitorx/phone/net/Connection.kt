package com.monitorx.phone.net

import java.io.DataInputStream
import java.io.OutputStream
import java.net.Socket
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.atomic.AtomicBoolean

/**
 * An established link to the PC. One thread reads frames, one thread writes them.
 * Writes are queued so callers (camera, UI) never block on the network.
 */
class Connection(
    private val socket: Socket,
    private val input: DataInputStream,
    private val output: OutputStream,
    private val onFrame: (Frame) -> Unit,
    private val onClosed: (Connection) -> Unit,
) {
    private val outbox = LinkedBlockingQueue<ByteArray>()
    private val closed = AtomicBoolean(false)

    val queuedFrames: Int get() = outbox.size

    fun start() {
        Thread({ readLoop() }, "monitorx-read").start()
        Thread({ writeLoop() }, "monitorx-write").start()
    }

    fun send(type: Int, payload: ByteArray = ByteArray(0)) {
        if (!closed.get()) outbox.offer(FrameCodec.encode(type, payload))
    }

    private fun readLoop() {
        try {
            while (!closed.get()) {
                val frame = FrameCodec.read(input) ?: break
                if (frame.type == MessageType.BYE) break
                onFrame(frame)
            }
        } catch (_: Exception) {
            // connection lost
        }
        close()
    }

    private fun writeLoop() {
        try {
            while (!closed.get()) {
                val data = outbox.take()
                if (data.isEmpty()) break // poison pill from close()
                output.write(data)
                output.flush()
            }
        } catch (_: Exception) {
            // connection lost
        }
        close()
    }

    fun close() {
        if (!closed.compareAndSet(false, true)) return
        outbox.clear()
        outbox.offer(ByteArray(0))
        try { socket.close() } catch (_: Exception) {}
        onClosed(this)
    }
}

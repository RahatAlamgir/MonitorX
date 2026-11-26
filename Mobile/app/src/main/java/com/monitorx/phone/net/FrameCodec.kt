package com.monitorx.phone.net

import java.io.DataInputStream
import java.io.EOFException
import java.io.IOException
import java.io.OutputStream

class Frame(val type: Int, val payload: ByteArray)

/** Frames are [type:1][length:4 big-endian][payload]. */
object FrameCodec {
    const val HEADER_SIZE = 5
    const val MAX_PAYLOAD = 32 * 1024 * 1024

    /** Builds a complete frame so it can be written with a single socket write. */
    fun encode(type: Int, payload: ByteArray = ByteArray(0)): ByteArray {
        val n = payload.size
        val out = ByteArray(HEADER_SIZE + n)
        out[0] = type.toByte()
        out[1] = (n ushr 24).toByte()
        out[2] = (n ushr 16).toByte()
        out[3] = (n ushr 8).toByte()
        out[4] = n.toByte()
        System.arraycopy(payload, 0, out, HEADER_SIZE, n)
        return out
    }

    fun write(out: OutputStream, type: Int, payload: ByteArray = ByteArray(0)) {
        out.write(encode(type, payload))
        out.flush()
    }

    /** Returns null on a clean end of stream before a new frame. */
    fun read(input: DataInputStream): Frame? {
        val header = ByteArray(HEADER_SIZE)
        val first = input.read()
        if (first < 0) return null
        header[0] = first.toByte()
        input.readFully(header, 1, HEADER_SIZE - 1)

        val length = ((header[1].toInt() and 0xFF) shl 24) or
            ((header[2].toInt() and 0xFF) shl 16) or
            ((header[3].toInt() and 0xFF) shl 8) or
            (header[4].toInt() and 0xFF)
        if (length < 0 || length > MAX_PAYLOAD) throw IOException("Bad frame length $length")

        val payload = ByteArray(length)
        try {
            input.readFully(payload)
        } catch (e: EOFException) {
            throw IOException("Connection closed mid-frame")
        }
        return Frame(header[0].toInt() and 0xFF, payload)
    }
}

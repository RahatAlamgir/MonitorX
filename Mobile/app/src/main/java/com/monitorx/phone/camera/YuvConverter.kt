package com.monitorx.phone.camera

import androidx.camera.core.ImageProxy

/** Converts CameraX YUV_420_888 frames to NV21 so they can be JPEG-compressed. */
object YuvConverter {
    fun toNv21(image: ImageProxy): ByteArray {
        val w = image.width
        val h = image.height
        val out = ByteArray(w * h * 3 / 2)

        // Luma: copy row by row (rows may be padded).
        val y = image.planes[0]
        val yBuf = y.buffer
        for (row in 0 until h) {
            yBuf.position(row * y.rowStride)
            yBuf.get(out, row * w, w)
        }

        // Chroma: NV21 wants interleaved V,U.
        val u = image.planes[1]
        val v = image.planes[2]
        val uBuf = u.buffer
        val vBuf = v.buffer
        var pos = w * h
        if (u.pixelStride == 2 && v.pixelStride == 2) {
            // Common case: the V plane already holds V,U,V,U… so copy whole rows (much faster).
            for (row in 0 until h / 2) {
                val base = row * v.rowStride
                val n = minOf(w, vBuf.limit() - base)
                vBuf.position(base)
                vBuf.get(out, pos, n)
                if (n < w) out[pos + w - 1] = uBuf.get(row * u.rowStride + (w - 2)) // last U is outside the V buffer
                pos += w
            }
        } else {
            for (row in 0 until h / 2) {
                for (col in 0 until w / 2) {
                    out[pos++] = vBuf.get(row * v.rowStride + col * v.pixelStride)
                    out[pos++] = uBuf.get(row * u.rowStride + col * u.pixelStride)
                }
            }
        }
        return out
    }
}

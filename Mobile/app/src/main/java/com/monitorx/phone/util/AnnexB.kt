package com.monitorx.phone.util

/** Helpers for raw H.264 (Annex-B) data. */
object AnnexB {
    private val START = byteArrayOf(0, 0, 0, 1)

    /** Finds the SPS (type 7) and PPS (type 8) NAL units. Each result includes a 00 00 00 01 prefix. */
    fun findParams(data: ByteArray, offset: Int, length: Int): Pair<ByteArray, ByteArray>? {
        val end = offset + length
        val starts = ArrayList<IntArray>() // [startCodePos, nalPos]
        var i = offset
        while (i + 3 < end) {
            if (data[i].toInt() == 0 && data[i + 1].toInt() == 0) {
                if (data[i + 2].toInt() == 1) { starts.add(intArrayOf(i, i + 3)); i += 3; continue }
                if (data[i + 2].toInt() == 0 && data[i + 3].toInt() == 1) { starts.add(intArrayOf(i, i + 4)); i += 4; continue }
            }
            i++
        }

        var sps: ByteArray? = null
        var pps: ByteArray? = null
        for (k in starts.indices) {
            val nalStart = starts[k][1]
            val nalEnd = if (k + 1 < starts.size) starts[k + 1][0] else end
            if (nalEnd <= nalStart) continue
            when (data[nalStart].toInt() and 0x1F) {
                7 -> sps = START + data.copyOfRange(nalStart, nalEnd)
                8 -> pps = START + data.copyOfRange(nalStart, nalEnd)
            }
        }
        return if (sps != null && pps != null) Pair(sps, pps) else null
    }
}

package com.monitorx.phone.net

import android.net.Uri

/** What the PC's QR code says: where the PC is (several addresses to try), its port, and the pairing code. */
data class PairingLink(val hosts: List<String>, val port: Int, val pin: String) {
    companion object {
        /** Parses monitorx://connect?h=ip1,ip2&p=27183&k=123456. Returns null for any other text. */
        fun parse(text: String): PairingLink? {
            val uri = try { Uri.parse(text.trim()) } catch (_: Exception) { return null }
            if (uri.scheme != "monitorx") return null
            val hosts = (uri.getQueryParameter("h") ?: "").split(',').map { it.trim() }.filter { it.isNotEmpty() }
            val port = uri.getQueryParameter("p")?.toIntOrNull() ?: return null
            if (hosts.isEmpty() || port !in 1..65535) return null
            return PairingLink(hosts, port, uri.getQueryParameter("k") ?: "")
        }
    }
}

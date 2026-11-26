package com.monitorx.phone.net

import android.os.Handler
import android.os.Looper
import android.os.SystemClock
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.InetSocketAddress

/** Listens for the PC's UDP beacon ("MONITORX1|name|port") and reports the PCs it hears. */
class Discovery(private val onChanged: (List<DiscoveredPc>) -> Unit) {
    private val main = Handler(Looper.getMainLooper())
    private val found = LinkedHashMap<String, DiscoveredPc>()
    @Volatile private var running = false
    private var socket: DatagramSocket? = null

    fun start() {
        if (running) return
        running = true
        Thread({
            try {
                val s = DatagramSocket(null)
                s.reuseAddress = true
                s.bind(InetSocketAddress(DISCOVERY_PORT))
                s.soTimeout = 1000
                socket = s
                val buf = ByteArray(512)
                while (running) {
                    try {
                        val p = DatagramPacket(buf, buf.size)
                        s.receive(p)
                        handle(String(p.data, 0, p.length, Charsets.UTF_8), p.address.hostAddress ?: continue)
                    } catch (_: java.net.SocketTimeoutException) {
                        // just refresh expiry below
                    }
                    publish()
                }
                s.close()
            } catch (_: Exception) {
                // discovery is optional; manual IP still works
            }
        }, "monitorx-discovery").start()
    }

    private fun handle(text: String, host: String) {
        val parts = text.split('|')
        if (parts.size < 3 || parts[0] != "MONITORX1") return
        val port = parts[2].toIntOrNull() ?: return
        found[host] = DiscoveredPc(parts[1], host, port, SystemClock.elapsedRealtime())
    }

    private fun publish() {
        val now = SystemClock.elapsedRealtime()
        found.values.removeAll { now - it.lastSeen > 6000 }
        val snapshot = found.values.toList()
        main.post { onChanged(snapshot) }
    }

    fun stop() {
        running = false
        try { socket?.close() } catch (_: Exception) {}
    }
}

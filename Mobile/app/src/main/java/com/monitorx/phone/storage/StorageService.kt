package com.monitorx.phone.storage

import android.content.Context
import com.monitorx.phone.net.MessageType
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.FileInputStream
import java.io.FileOutputStream
import java.io.OutputStream
import java.util.concurrent.Executors

/** Answers the PC's file requests: list folders, send files, receive files. */
class StorageService(
    private val context: Context,
    private val send: (type: Int, payload: ByteArray) -> Unit,
) {
    private val io = Executors.newSingleThreadExecutor { Thread(it, "monitorx-files") }
    private var putStream: OutputStream? = null
    private var putError: String? = null

    /** Called on the network thread. Returns true if the message was a file message. */
    fun handle(type: Int, payload: ByteArray): Boolean {
        when (type) {
            MessageType.FILE_LIST_REQ -> io.execute { list(pathOf(payload)) }
            MessageType.FILE_GET -> io.execute { get(pathOf(payload)) }
            MessageType.FILE_PUT_START -> io.execute { putStart(pathOf(payload)) }
            MessageType.FILE_PUT_CHUNK -> io.execute { putChunk(payload) }
            MessageType.FILE_PUT_END -> io.execute { putEnd() }
            else -> return false
        }
        return true
    }

    fun close() {
        io.execute { closePut() }
        io.shutdown()
    }

    private fun pathOf(payload: ByteArray) = JSONObject(String(payload, Charsets.UTF_8)).optString("path", "")

    private fun noAccess() = "Allow “All files access” for MonitorX on the phone (open the app → Allow file access)."

    // ---- list ----

    private fun list(path: String) {
        val reply = JSONObject().put("path", path)
        try {
            if (!StorageAccess.hasPermission(context)) throw SecurityException(noAccess())
            val dir = StorageAccess.resolve(path) ?: throw SecurityException("Path not allowed.")
            if (!dir.isDirectory) throw IllegalArgumentException("Not a folder.")
            val entries = JSONArray()
            dir.listFiles()?.forEach { f ->
                entries.put(JSONObject().put("name", f.name).put("isDir", f.isDirectory)
                    .put("size", if (f.isFile) f.length() else 0).put("modified", f.lastModified()))
            }
            reply.put("path", dir.path).put("entries", entries)
        } catch (e: Exception) {
            reply.put("entries", JSONArray()).put("error", e.message ?: "Could not list folder.")
        }
        send(MessageType.FILE_LIST_RESP, reply.toString().toByteArray(Charsets.UTF_8))
    }

    // ---- download (phone → PC) ----

    private fun get(path: String) {
        try {
            if (!StorageAccess.hasPermission(context)) throw SecurityException(noAccess())
            val file = StorageAccess.resolve(path) ?: throw SecurityException("Path not allowed.")
            if (!file.isFile) throw IllegalArgumentException("Not a file.")

            val total = file.length()
            var sent = 0L
            val buffer = ByteArray(CHUNK)
            FileInputStream(file).use { input ->
                if (total == 0L) { sendData(0x01, buffer, 0); return }
                while (true) {
                    val n = input.read(buffer)
                    if (n <= 0) break
                    sent += n
                    sendData(if (sent >= total) 0x01 else 0x00, buffer, n)
                }
            }
        } catch (e: Exception) {
            val msg = (e.message ?: "Could not read file.").toByteArray(Charsets.UTF_8)
            sendData(0x02, msg, msg.size)
        }
    }

    private fun sendData(flags: Int, data: ByteArray, length: Int) {
        val payload = ByteArray(length + 1)
        payload[0] = flags.toByte()
        System.arraycopy(data, 0, payload, 1, length)
        send(MessageType.FILE_DATA, payload)
    }

    // ---- upload (PC → phone) ----

    private fun putStart(path: String) {
        closePut()
        putError = null
        try {
            if (!StorageAccess.hasPermission(context)) throw SecurityException(noAccess())
            val file = StorageAccess.resolve(path) ?: throw SecurityException("Path not allowed.")
            file.parentFile?.mkdirs()
            putStream = FileOutputStream(file)
        } catch (e: Exception) {
            putError = e.message ?: "Could not create file."
        }
    }

    private fun putChunk(data: ByteArray) {
        try { putStream?.write(data) } catch (e: Exception) { putError = e.message ?: "Write failed."; closePut() }
    }

    private fun putEnd() {
        closePut()
        val result = JSONObject().put("ok", putError == null)
        putError?.let { result.put("error", it) }
        send(MessageType.FILE_PUT_RESULT, result.toString().toByteArray(Charsets.UTF_8))
    }

    private fun closePut() {
        try { putStream?.close() } catch (_: Exception) {}
        putStream = null
    }

    private companion object {
        const val CHUNK = 256 * 1024
    }
}

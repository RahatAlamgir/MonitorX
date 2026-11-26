package com.monitorx.phone.ui

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Bundle
import android.widget.TextView
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.ImageProxy
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.core.content.ContextCompat
import com.google.zxing.BinaryBitmap
import com.google.zxing.DecodeHintType
import com.google.zxing.PlanarYUVLuminanceSource
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.qrcode.QRCodeReader
import com.monitorx.phone.R
import com.monitorx.phone.net.PairingLink
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

/** Scans the PC's QR code and returns the connection details to [MainActivity]. */
class ScanActivity : AppCompatActivity() {
    private val executor = Executors.newSingleThreadExecutor()
    private val done = AtomicBoolean(false)
    private val reader = QRCodeReader()
    private lateinit var hint: TextView

    private val permission = registerForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
        if (granted) startCamera() else hint.text = "Camera permission is needed to scan the QR code."
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_scan)
        hint = findViewById(R.id.hint)

        if (ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) startCamera()
        else permission.launch(Manifest.permission.CAMERA)
    }

    private fun startCamera() {
        val future = ProcessCameraProvider.getInstance(this)
        future.addListener({
            val provider = future.get()
            val preview = Preview.Builder().build()
            preview.setSurfaceProvider(findViewById<PreviewView>(R.id.preview).surfaceProvider)

            val analysis = ImageAnalysis.Builder()
                .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                .build()
            analysis.setAnalyzer(executor) { image -> scan(image) }

            try {
                provider.unbindAll()
                provider.bindToLifecycle(this, CameraSelector.DEFAULT_BACK_CAMERA, preview, analysis)
            } catch (e: Exception) {
                hint.text = "Could not open the camera: ${e.message}"
            }
        }, ContextCompat.getMainExecutor(this))
    }

    /** Reads only the brightness plane, which is all a QR decoder needs. */
    private fun scan(image: ImageProxy) {
        try {
            if (done.get()) return
            val plane = image.planes[0]
            val buffer = plane.buffer
            val rowStride = plane.rowStride
            val data = ByteArray(buffer.remaining())
            buffer.get(data)

            val source = PlanarYUVLuminanceSource(data, rowStride, image.height, 0, 0, image.width, image.height, false)
            val result = try {
                reader.decode(BinaryBitmap(HybridBinarizer(source)), mapOf(DecodeHintType.TRY_HARDER to true))
            } catch (_: Exception) {
                reader.reset()
                null
            } ?: return

            val link = PairingLink.parse(result.text)
            if (link == null) {
                runOnUiThread { hint.text = "That QR code isn't from MonitorX. Scan the one in the PC app." }
                return
            }
            if (done.compareAndSet(false, true)) {
                setResult(RESULT_OK, Intent()
                    .putExtra(EXTRA_HOSTS, link.hosts.toTypedArray())
                    .putExtra(EXTRA_PORT, link.port)
                    .putExtra(EXTRA_PIN, link.pin))
                finish()
            }
        } finally {
            image.close()
        }
    }

    override fun onDestroy() {
        super.onDestroy()
        executor.shutdown()
    }

    companion object {
        const val EXTRA_HOSTS = "hosts"
        const val EXTRA_PORT = "port"
        const val EXTRA_PIN = "pin"
    }
}

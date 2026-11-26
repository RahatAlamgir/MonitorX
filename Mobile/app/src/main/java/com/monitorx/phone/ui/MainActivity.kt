package com.monitorx.phone.ui

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.Button
import androidx.activity.result.contract.ActivityResultContracts
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.TextView
import androidx.appcompat.app.AppCompatActivity
import com.monitorx.phone.R
import com.monitorx.phone.net.DiscoveredPc
import com.monitorx.phone.net.Discovery
import com.monitorx.phone.net.Link
import com.monitorx.phone.net.TCP_PORT
import com.monitorx.phone.storage.StorageAccess
import com.monitorx.phone.util.Prefs

/**
 * Start screen. USB: the PC launches this app and it connects by itself.
 * Wi-Fi: pick a PC from the list (or type its address) and enter the pairing code.
 */
class MainActivity : AppCompatActivity(), Link.Listener {
    private lateinit var prefs: Prefs
    private lateinit var status: TextView
    private lateinit var pcList: LinearLayout
    private lateinit var pcHint: TextView
    private lateinit var hostEdit: EditText
    private lateinit var pinEdit: EditText
    private lateinit var storageState: TextView
    private val discovery = Discovery { showPcs(it) }

    /** The QR scanner returns the PC's addresses, port and code; connect right away and remember them. */
    private val scanLauncher = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { result ->
        val data = result.data ?: return@registerForActivityResult
        val hosts = data.getStringArrayExtra(ScanActivity.EXTRA_HOSTS)?.toList() ?: return@registerForActivityResult
        val port = data.getIntExtra(ScanActivity.EXTRA_PORT, TCP_PORT)
        val pin = data.getStringExtra(ScanActivity.EXTRA_PIN) ?: ""
        prefs.hosts = hosts.joinToString(",")
        prefs.port = port
        prefs.pin = pin
        pinEdit.setText(pin)
        hostEdit.setText(hosts.first())
        findViewById<Button>(R.id.reconnect).visibility = View.VISIBLE
        Link.connect(this, hosts, port, pin)
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)
        prefs = Prefs(this)

        status = findViewById(R.id.status)
        pcList = findViewById(R.id.pcList)
        pcHint = findViewById(R.id.pcHint)
        hostEdit = findViewById(R.id.host)
        pinEdit = findViewById(R.id.pin)
        storageState = findViewById(R.id.storageState)

        hostEdit.setText(prefs.host)
        pinEdit.setText(prefs.pin)

        findViewById<Button>(R.id.connect).setOnClickListener { connectWifi(hostEdit.text.toString().trim(), TCP_PORT) }
        findViewById<Button>(R.id.scanQr).setOnClickListener { scanLauncher.launch(Intent(this, ScanActivity::class.java)) }
        findViewById<Button>(R.id.reconnect).apply {
            visibility = if (prefs.hosts.isNotEmpty()) View.VISIBLE else View.GONE
            setOnClickListener { Link.connect(this@MainActivity, prefs.hosts.split(','), prefs.port, prefs.pin) }
        }
        findViewById<Button>(R.id.allowFiles).setOnClickListener { startActivity(StorageAccess.permissionIntent(this)) }

        handleIntent(intent)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        setIntent(intent)
        handleIntent(intent)
    }

    /** The PC starts us over USB with --ez usb true --ei port N. */
    private fun handleIntent(intent: Intent?) {
        if (intent?.getBooleanExtra("usb", false) == true) {
            val port = intent.getIntExtra("port", TCP_PORT)
            Link.connect(this, "127.0.0.1", port, "")
        }
    }

    private fun connectWifi(host: String, port: Int) {
        if (host.isEmpty()) { status.text = "Enter the PC address or tap a PC from the list."; return }
        prefs.host = host
        prefs.pin = pinEdit.text.toString().trim()
        Link.connect(this, host, port, prefs.pin)
    }

    private fun showPcs(pcs: List<DiscoveredPc>) {
        pcList.removeAllViews()
        pcHint.text = if (pcs.isEmpty()) "Looking for PCs on this Wi-Fi…" else "Tap your PC:"
        for (pc in pcs) {
            val b = Button(this)
            b.text = "${pc.name}  (${pc.host})"
            b.setOnClickListener { hostEdit.setText(pc.host); connectWifi(pc.host, pc.port) }
            pcList.addView(b)
        }
    }

    override fun onState(state: Link.State, message: String) {
        status.text = message
        if (state == Link.State.CONNECTED) startActivity(Intent(this, DisplayActivity::class.java))
    }

    override fun onStart() {
        super.onStart()
        Link.addListener(this)
        discovery.start()
        status.text = Link.lastMessage
        if (Link.state == Link.State.CONNECTED) startActivity(Intent(this, DisplayActivity::class.java))
    }

    override fun onResume() {
        super.onResume()
        storageState.text = if (StorageAccess.hasPermission(this)) "File access: allowed ✓"
        else "File access: not allowed yet. Needed only if you want to browse phone files from the PC."
    }

    override fun onStop() {
        super.onStop()
        Link.removeListener(this)
        discovery.stop()
    }
}

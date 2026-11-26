package com.monitorx.phone.net

/** Message ids on the wire. Keep in sync with Plan/PROTOCOL.md and the PC MessageType.cs. */
object MessageType {
    const val HELLO = 1
    const val HELLO_ACK = 2
    const val CONFIG = 3
    const val VIDEO = 4
    const val TOUCH = 5
    const val CAMERA_FRAME = 6
    const val CAMERA_CONTROL = 7
    const val FILE_LIST_REQ = 8
    const val FILE_LIST_RESP = 9
    const val FILE_GET = 10
    const val FILE_DATA = 11
    const val FILE_PUT_START = 12
    const val FILE_PUT_CHUNK = 13
    const val FILE_PUT_END = 14
    const val FILE_PUT_RESULT = 15
    const val PING = 16
    const val PONG = 17
    const val BYE = 18
    const val STATS = 19
}

const val TCP_PORT = 27183
const val DISCOVERY_PORT = 27184

package com.discordtextstudio.overlay

import android.content.Context
import android.graphics.*
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.FileOutputStream
import kotlin.math.ceil
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt

object RainbowGifGenerator {

    fun generateToShareFile(context: Context, rawText: String): File {
        val clean = rawText
            .replace(Regex("```[a-zA-Z0-9_-]*\\n?"), "")
            .replace("```", "")
            .replace(Regex("\u001B\\[[0-9;]*m"), "")
            .trim()
            .ifEmpty { "Discord Text Studio" }

        val lines = clean.lines().take(5)
        val paint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
            textSize = 44f
            typeface = Typeface.create(Typeface.DEFAULT, Typeface.BOLD)
            textAlign = Paint.Align.CENTER
        }

        val maxW = lines.maxOf { paint.measureText(it) }
        val width = max(160, min(720, ceil(maxW).toInt() + 48))
        val lineH = 54
        val height = max(72, lines.size * lineH + 36)

        val colors = intArrayOf(
            Color.rgb(0xFF, 0x4B, 0x4B),
            Color.rgb(0xFF, 0xB8, 0x33),
            Color.rgb(0x4A, 0xDE, 0x80),
            Color.rgb(0x22, 0xD3, 0xEE),
            Color.rgb(0x60, 0xA5, 0xFA),
            Color.rgb(0xE8, 0x79, 0xF9),
            Color.rgb(0xFF, 0x4B, 0x4B)
        )

        val frameCount = 16
        val bmp = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888)
        val canvas = Canvas(bmp)
        val pixels = IntArray(width * height)
        val frames = ArrayList<ByteArray>(frameCount)

        for (f in 0 until frameCount) {
            val phase = f.toFloat() / frameCount
            canvas.drawColor(Color.rgb(0x31, 0x33, 0x38))

            val shift = phase * width
            paint.shader = LinearGradient(
                shift, 0f, shift + width.toFloat(), 0f,
                colors, null, Shader.TileMode.REPEAT
            )

            val startY = height / 2f - ((lines.size - 1) * lineH) / 2f + 15f
            lines.forEachIndexed { idx, line ->
                canvas.drawText(line, width / 2f, startY + idx * lineH, paint)
            }

            bmp.getPixels(pixels, 0, width, 0, 0, width, height)
            val idxBuf = ByteArray(pixels.size)
            for (i in pixels.indices) {
                val c = pixels[i]
                val r = (c shr 16) and 0xFF
                val g = (c shr 8) and 0xFF
                val b = c and 0xFF
                idxBuf[i] = if (kotlin.math.abs(r - g) < 8 && kotlin.math.abs(g - b) < 8) {
                    (216 + ((r / 255f) * 39f).roundToInt()).toByte()
                } else {
                    (((r / 51f).roundToInt() * 36) + ((g / 51f).roundToInt() * 6) + (b / 51f).roundToInt()).toByte()
                }
            }
            frames.add(idxBuf)
        }
        bmp.recycle()

        val shareDir = File(context.cacheDir, "shared").apply { mkdirs() }
        val outFile = File(shareDir, "rainbow_text.gif")
        FileOutputStream(outFile).use { fos ->
            fos.write(encodeGif89a(frames, width, height, 5))
        }
        return outFile
    }

    private fun encodeGif89a(frames: List<ByteArray>, width: Int, height: Int, delayCs: Int): ByteArray {
        val out = ByteArrayOutputStream(frames.size * 4096)
        fun writeU16(v: Int) {
            out.write(v and 0xFF)
            out.write((v shr 8) and 0xFF)
        }

        out.write("GIF89a".toByteArray(Charsets.US_ASCII))
        writeU16(width)
        writeU16(height)
        out.write(0xF7)
        out.write(0x00)
        out.write(0x00)

        for (r in 0..5) for (g in 0..5) for (b in 0..5) {
            out.write((r * 51))
            out.write((g * 51))
            out.write((b * 51))
        }
        for (i in 0 until 40) {
            val v = ((i / 39f) * 255f).roundToInt()
            out.write(v); out.write(v); out.write(v)
        }

        // NETSCAPE2.0 infinite loop
        out.write(byteArrayOf(0x21, 0xFF.toByte(), 0x0B))
        out.write("NETSCAPE2.0".toByteArray(Charsets.US_ASCII))
        out.write(byteArrayOf(0x03, 0x01, 0x00, 0x00, 0x00))

        for (idx in frames) {
            out.write(byteArrayOf(0x21, 0xF9.toByte(), 0x04, 0x04))
            writeU16(delayCs)
            out.write(0x00); out.write(0x00)

            out.write(0x2C)
            writeU16(0); writeU16(0)
            writeU16(width); writeU16(height)
            out.write(0x00)

            val compressed = lzwEncode(idx)
            out.write(8) // LZW min code size
            var off = 0
            while (off < compressed.size) {
                val chunk = min(255, compressed.size - off)
                out.write(chunk)
                out.write(compressed, off, chunk)
                off += chunk
            }
            out.write(0x00)
        }

        out.write(0x3B)
        return out.toByteArray()
    }

    private fun lzwEncode(indices: ByteArray): ByteArray {
        val clearCode = 256
        val eoiCode = 257
        var codeSize = 9
        var nextCode = 258
        val dict = HashMap<Int, Int>(4096)
        val out = ByteArrayOutputStream(indices.size)
        var bitBuf = 0
        var bitCnt = 0

        fun writeCode(code: Int) {
            bitBuf = bitBuf or (code shl bitCnt)
            bitCnt += codeSize
            while (bitCnt >= 8) {
                out.write(bitBuf and 0xFF)
                bitBuf = bitBuf ushr 8
                bitCnt -= 8
            }
        }

        writeCode(clearCode)
        var prefix = indices[0].toInt() and 0xFF
        for (i in 1 until indices.size) {
            val k = indices[i].toInt() and 0xFF
            val key = (prefix shl 8) or k
            val existing = dict[key]
            if (existing != null) {
                prefix = existing
            } else {
                writeCode(prefix)
                if (nextCode < 4096) {
                    dict[key] = nextCode++
                    if (nextCode > (1 shl codeSize) && codeSize < 12) codeSize++
                } else {
                    writeCode(clearCode)
                    dict.clear()
                    codeSize = 9
                    nextCode = 258
                }
                prefix = k
            }
        }
        writeCode(prefix)
        writeCode(eoiCode)
        if (bitCnt > 0) out.write(bitBuf and 0xFF)
        return out.toByteArray()
    }
}

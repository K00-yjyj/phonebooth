package com.ssafy.backend.board;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import java.awt.image.BufferedImage;
import java.io.ByteArrayInputStream;
import java.io.ByteArrayOutputStream;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.zip.CRC32;
import javax.imageio.ImageIO;
import org.junit.jupiter.api.Test;

// 올린 사진의 위치·텍스트 메타데이터는 지우고, JPEG 회전 정보만 남긴다.
class ImageMetadataTests {
    private static final String SECRET = "GPS-37.5665,126.9780";

    @Test
    void jpegLosesExifButKeepsOrientation() throws Exception {
        byte[] jpeg = encode("jpg");
        // SOI 바로 뒤에 Orientation=6과 위치 문자열이 든 EXIF를 넣는다.
        byte[] secret = SECRET.getBytes(StandardCharsets.US_ASCII);
        ByteBuffer tiff = ByteBuffer.allocate(8 + 2 + 12 + 4 + secret.length);
        tiff.put(new byte[] {'M', 'M', 0, 42, 0, 0, 0, 8});
        tiff.putShort((short) 1).putShort((short) 0x0112).putShort((short) 3).putInt(1);
        tiff.putShort((short) 6).putShort((short) 0).putInt(0).put(secret);
        byte[] payload = concat("Exif\0\0".getBytes(StandardCharsets.ISO_8859_1), tiff.array());
        byte[] app1 =
                concat(
                        new byte[] {
                            (byte) 0xFF,
                            (byte) 0xE1,
                            (byte) ((payload.length + 2) >> 8),
                            (byte) (payload.length + 2)
                        },
                        payload);
        byte[] withExif = concat(concat(new byte[] {jpeg[0], jpeg[1]}, app1), slice(jpeg, 2));

        byte[] stripped = ImageMetadata.strip(withExif, "jpg");

        assertFalse(contains(stripped, secret));
        assertTrue(contains(stripped, "Exif\0\0MM".getBytes(StandardCharsets.ISO_8859_1)));
        assertTrue(contains(stripped, new byte[] {0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6}));
        assertNotNull(ImageIO.read(new ByteArrayInputStream(stripped)));
    }

    @Test
    void pngLosesTextChunks() throws Exception {
        byte[] png = encode("png");
        byte[] data = ("Comment\0" + SECRET).getBytes(StandardCharsets.ISO_8859_1);
        byte[] type = "tEXt".getBytes(StandardCharsets.ISO_8859_1);
        CRC32 crc = new CRC32();
        crc.update(type);
        crc.update(data);
        ByteBuffer chunk = ByteBuffer.allocate(12 + data.length);
        chunk.putInt(data.length).put(type).put(data).putInt((int) crc.getValue());
        // IEND(마지막 12바이트) 앞에 넣는다.
        int iend = png.length - 12;
        byte[] withText = concat(concat(slice(png, 0, iend), chunk.array()), slice(png, iend));

        byte[] stripped = ImageMetadata.strip(withText, "png");

        assertFalse(contains(stripped, SECRET.getBytes(StandardCharsets.ISO_8859_1)));
        assertEquals(png.length, stripped.length);
        assertNotNull(ImageIO.read(new ByteArrayInputStream(stripped)));
    }

    private static byte[] encode(String format) throws Exception {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        ImageIO.write(new BufferedImage(8, 8, BufferedImage.TYPE_INT_RGB), format, out);
        return out.toByteArray();
    }

    private static byte[] concat(byte[] a, byte[] b) {
        byte[] out = new byte[a.length + b.length];
        System.arraycopy(a, 0, out, 0, a.length);
        System.arraycopy(b, 0, out, a.length, b.length);
        return out;
    }

    private static byte[] slice(byte[] bytes, int from) {
        return slice(bytes, from, bytes.length);
    }

    private static byte[] slice(byte[] bytes, int from, int to) {
        byte[] out = new byte[to - from];
        System.arraycopy(bytes, from, out, 0, out.length);
        return out;
    }

    private static boolean contains(byte[] bytes, byte[] part) {
        outer:
        for (int i = 0; i + part.length <= bytes.length; i++) {
            for (int j = 0; j < part.length; j++) {
                if (bytes[i + j] != part[j]) {
                    continue outer;
                }
            }
            return true;
        }
        return false;
    }
}

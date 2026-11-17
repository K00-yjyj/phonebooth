package com.ssafy.backend.board;

import java.io.ByteArrayOutputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.Set;

/**
 * 올린 사진의 메타데이터(EXIF·XMP·텍스트)를 지운다. 휴대폰 사진은 EXIF에 촬영 위치(GPS)가 들어 있어 그대로 공개하면 안 된다. 다시 인코딩하지 않고 메타데이터
 * 덩어리만 빼므로 화질은 그대로다. JPEG는 사진이 돌아가 보이지 않게 회전 정보(Orientation)만 새 EXIF로 남긴다. 구조를 모르는 파일은 손대지 않고 그대로
 * 돌려준다(이미 디코딩 검사를 통과한 파일만 들어온다).
 */
final class ImageMetadata {
    private static final byte[] EXIF_HEADER = "Exif\0\0".getBytes(StandardCharsets.ISO_8859_1);
    private static final int ORIENTATION_TAG = 0x0112;
    // PNG에서 지우는 덩어리: EXIF, 텍스트(작성 프로그램·설명·좌표 등이 들어갈 수 있다).
    private static final Set<String> PNG_METADATA = Set.of("eXIf", "tEXt", "iTXt", "zTXt");

    private ImageMetadata() {}

    static byte[] strip(byte[] bytes, String extension) {
        try {
            return switch (extension) {
                case "jpg" -> stripJpeg(bytes);
                case "png" -> stripPng(bytes);
                case "webp" -> stripWebp(bytes);
                default -> bytes;
            };
        } catch (RuntimeException unexpectedLayout) {
            return bytes;
        }
    }

    // JPEG: SOS(영상 데이터) 전까지의 APP1(EXIF·XMP)·APP13(IPTC)·COM(주석) 구간을 뺀다.
    private static byte[] stripJpeg(byte[] bytes) {
        if ((bytes[0] & 0xFF) != 0xFF || (bytes[1] & 0xFF) != 0xD8) {
            return bytes;
        }
        ByteArrayOutputStream out = new ByteArrayOutputStream(bytes.length);
        out.write(bytes, 0, 2);
        int orientation = 1;
        boolean wroteOrientation = false;
        int pos = 2;
        while (pos + 4 <= bytes.length && (bytes[pos] & 0xFF) == 0xFF) {
            int marker = bytes[pos + 1] & 0xFF;
            if (marker == 0xDA) {
                break;
            }
            int length = ((bytes[pos + 2] & 0xFF) << 8) | (bytes[pos + 3] & 0xFF);
            int end = pos + 2 + length;
            if (end > bytes.length) {
                return bytes;
            }
            boolean exif = marker == 0xE1 && startsWith(bytes, pos + 4, EXIF_HEADER);
            if (exif) {
                try {
                    orientation = orientation(bytes, pos + 4 + EXIF_HEADER.length, end);
                } catch (RuntimeException brokenExif) {
                    // 회전 정보를 못 읽어도 위치 정보는 지워야 하므로 EXIF는 그대로 뺀다.
                    orientation = 1;
                }
            }
            if (marker == 0xE1 || marker == 0xED || marker == 0xFE) {
                // 첫 메타데이터 자리에 회전 정보만 담은 EXIF를 둔다.
                if (exif && orientation != 1 && !wroteOrientation) {
                    writeOrientationExif(out, orientation);
                    wroteOrientation = true;
                }
            } else {
                out.write(bytes, pos, end - pos);
            }
            pos = end;
        }
        out.write(bytes, pos, bytes.length - pos);
        return out.toByteArray();
    }

    private static int orientation(byte[] bytes, int tiff, int end) {
        ByteOrder order = bytes[tiff] == 'M' ? ByteOrder.BIG_ENDIAN : ByteOrder.LITTLE_ENDIAN;
        ByteBuffer buffer = ByteBuffer.wrap(bytes, 0, end).order(order);
        int ifd = tiff + buffer.getInt(tiff + 4);
        int count = buffer.getShort(ifd) & 0xFFFF;
        for (int i = 0; i < count; i++) {
            int entry = ifd + 2 + i * 12;
            if ((buffer.getShort(entry) & 0xFFFF) == ORIENTATION_TAG) {
                int value = buffer.getShort(entry + 8) & 0xFFFF;
                return value >= 1 && value <= 8 ? value : 1;
            }
        }
        return 1;
    }

    // APP1 "Exif\0\0" + 빅엔디언 TIFF 헤더 + 항목 1개(Orientation, SHORT) + 다음 IFD 없음.
    private static void writeOrientationExif(ByteArrayOutputStream out, int orientation) {
        ByteBuffer exif = ByteBuffer.allocate(2 + EXIF_HEADER.length + 8 + 2 + 12 + 4);
        exif.putShort((short) (exif.capacity()));
        exif.put(EXIF_HEADER);
        exif.put(new byte[] {'M', 'M', 0, 42, 0, 0, 0, 8});
        exif.putShort((short) 1);
        exif.putShort((short) ORIENTATION_TAG).putShort((short) 3).putInt(1);
        exif.putShort((short) orientation).putShort((short) 0);
        exif.putInt(0);
        out.write(0xFF);
        out.write(0xE1);
        out.write(exif.array(), 0, exif.capacity());
    }

    // PNG: 8바이트 서명 뒤 [길이 4][종류 4][데이터][CRC 4] 덩어리들. 메타데이터 덩어리만 통째로 뺀다.
    private static byte[] stripPng(byte[] bytes) {
        ByteArrayOutputStream out = new ByteArrayOutputStream(bytes.length);
        out.write(bytes, 0, 8);
        int pos = 8;
        while (pos + 12 <= bytes.length) {
            int length = ByteBuffer.wrap(bytes, pos, 4).getInt();
            int end = pos + 12 + length;
            if (length < 0 || end > bytes.length) {
                return bytes;
            }
            String type = new String(bytes, pos + 4, 4, StandardCharsets.ISO_8859_1);
            if (!PNG_METADATA.contains(type)) {
                out.write(bytes, pos, end - pos);
            }
            pos = end;
        }
        return out.toByteArray();
    }

    // WebP: RIFF 안의 EXIF·XMP 덩어리를 빼고 RIFF 크기와 VP8X 플래그(EXIF·XMP 있음)를 고친다.
    private static byte[] stripWebp(byte[] bytes) {
        ByteArrayOutputStream body = new ByteArrayOutputStream(bytes.length);
        int pos = 12;
        while (pos + 8 <= bytes.length) {
            String type = new String(bytes, pos, 4, StandardCharsets.ISO_8859_1);
            int size = ByteBuffer.wrap(bytes, pos + 4, 4).order(ByteOrder.LITTLE_ENDIAN).getInt();
            int end = pos + 8 + size + (size & 1);
            if (size < 0 || end > bytes.length) {
                return bytes;
            }
            if (!type.equals("EXIF") && !type.equals("XMP ")) {
                byte[] chunk = Arrays.copyOfRange(bytes, pos, end);
                if (type.equals("VP8X")) {
                    chunk[8] &= (byte) ~0x0C;
                }
                body.write(chunk, 0, chunk.length);
            }
            pos = end;
        }
        ByteBuffer out = ByteBuffer.allocate(12 + body.size()).order(ByteOrder.LITTLE_ENDIAN);
        out.put(bytes, 0, 4).putInt(4 + body.size()).put(bytes, 8, 4).put(body.toByteArray());
        return out.array();
    }

    private static boolean startsWith(byte[] bytes, int offset, byte[] prefix) {
        return bytes.length >= offset + prefix.length
                && Arrays.equals(bytes, offset, offset + prefix.length, prefix, 0, prefix.length);
    }
}

// 파일 이름·형식은 바꿔 달 수 있으므로 앞 몇 바이트(매직 바이트)로 실제 이미지인지 본다.
// 서버(ImageStore)도 같은 기준으로 다시 거른다.
const SIGNATURES: { type: string; bytes: (number | null)[] }[] = [
  { type: 'image/jpeg', bytes: [0xff, 0xd8, 0xff] },
  { type: 'image/png', bytes: [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a] },
  { type: 'image/gif', bytes: [0x47, 0x49, 0x46, 0x38, null, 0x61] }, // GIF87a, GIF89a
  // RIFF....WEBP, 가운데 4바이트는 파일 크기.
  {
    type: 'image/webp',
    bytes: [0x52, 0x49, 0x46, 0x46, null, null, null, null, 0x57, 0x45, 0x42, 0x50],
  },
];

export const NOT_AN_IMAGE = 'JPG, PNG, WEBP, GIF 이미지만 올릴 수 있습니다.';

/** 실제 이미지면 형식(image/png 등), 아니면 null. */
export async function sniffImageType(file: File): Promise<string | null> {
  const head = new Uint8Array(await file.slice(0, 12).arrayBuffer());
  const match = SIGNATURES.find(({ bytes }) =>
    bytes.every((byte, index) => byte === null || head[index] === byte),
  );
  return match?.type ?? null;
}

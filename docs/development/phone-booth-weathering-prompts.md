# 전화부스 먼지·녹 텍스처 생성 기록

S15P31E107-302. OpenAI 내장 `image_gen` 도구로 투명 PNG를 생성했다. 생성 이미지의 알파를 보존해 Unity 재질로 적용했으며, 원본 GLB는 수정하지 않았다.

## 저장한 에셋

- `Assets/_Project/Art/Models/PhoneBooth/BoothGlassDust.png`: 1024×1536 RGBA. 같은 이름의 `.mat`에 연결하며 최종 알파 배율은 0.42다.
- `Assets/_Project/Art/Models/PhoneBooth/BoothCornerRust.png`: 1254×1254 RGBA. 같은 이름의 `.mat`에 연결하며 최종 알파 배율은 0.90이다.
- `Assets/_Project/Art/Models/PhoneBooth/BoothWeatheredGlass.mat`: 기존 GLB 유리 재질을 복제했다. 기존 얼룩 알파 1.6배, roughness 0.62.

## 먼지 생성 프롬프트

Use case: photorealistic-natural. Asset type: RGBA game material overlay texture for one tall glass panel, portrait 1024x1536. Generate a flat, orthographic, unlit surface texture ONLY: subtle aged gray-beige dust on old telephone booth window glass. Genuinely transparent background, most of the center nearly transparent, extremely thin irregular cloudy dust haze and very fine scattered dust particles, uneven soft wispy wiped streaks, slightly denser dirty deposits close to perimeter and especially lower corners. Natural asymmetrical weathering, microscopic hairline scratches sparsely. Keep interior 75 percent clear and see-through. Gentle edge buildup, no solid outline or rectangular border. No visible glass object, frame, scene, reflections of surroundings, text, watermarks, checkerboard, cracked glass, large blobs, blood or heavy rust. Flat neutral material color suitable for alpha blending on transparent Unity glass.

## 녹 생성 프롬프트

Use case: photorealistic-natural. Asset type: RGBA rust decal for worn red painted metal booth corners, 1024x1024 square. A single natural sparse irregular patch of corroded metal: dark brown porous pitted rust with a few muted burnt orange flaky highlights and tiny chipped metal gray specks. Genuinely transparent surrounding background and broken semi-transparent perimeter. Concentrate rust in an uneven small crescent/triangular cluster at lower left, with thin branching flecks trailing diagonally inward; broad upper right mostly empty transparent. Weathering on chipped edges, not a hole. Flat orthographic albedo, neutral no lighting or shadows, no surface/background panel, no red paint outside the patch, no text, no blood, no frame, no checkerboard. Photorealistic fine material detail, subdued earthy colors; no saturated orange large blob and no continuous geometric border. This will be overlaid on existing red metal edge seams in a realistic game.

사용자가 처음에는 아주 옅게, 이후에는 조금 더 뿌옇고 녹이 보이게 요청해 재질 강도와 배치 크기를 조정했다. 최종 결과와 검증 범위는 [전화부스 문서](phone-booth.md)에 기록했다.

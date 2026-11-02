# 전화기 액정 전용 Monoplex KR

- 제작·배포: Kim Yangsu, <https://github.com/y-kim/monoplex>
- 원본: 정식 Monoplex KR 1.1.0의 `MonoplexKR-Regular.ttf` (Nerd Font가 아닌 일반판)
- 배포: <https://github.com/y-kim/monoplex/releases/tag/monoplex-kr-1.1.0>
- 원본 SHA-256: `69e7b13361d73eae0d6f9465ae3840017661214621a52048992206e742792381`
- `LICENSE.md`는 해당 배포본의 저작권 고지와 SIL OFL 1.1 전문이다. 상업용 게임에 포함할 때도 이 고지를 함께 유지한다. 폰트 파일 자체를 단독 판매하지 않는다.

`Telephone-MonoplexKR.asset`은 원본을 참조하는 TMP SDF 폰트다. 샘플링 48, padding 5, SDFAA, 1024×1024, Bilinear 필터와 동적 추가 아틀라스를 사용한다. 현재 문구를 미리 추가하고 사용자 이름 등 새로운 한글·영문은 같은 원본에서 동적으로 추가한다. 빌드 때 편집 중 추가된 동적 데이터를 비우도록 설정한다.

TMP 배율은 1이며 행 높이·상승선·하강선은 원본 값을 사용한다.

한글·영문 `FrontendFonts/Telephone`은 같은 폰트를 가리킨다. 전화기 액정의 지도·회선 점검·수리 메모와 탭 텍스트에만 연결하며, 공용 `UI`·손 PDA의 `PDA` 항목은 기존 폰트를 유지한다.

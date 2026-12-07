# 001 — Terrain 바닥 + 넓은 호수 + 다리

상태: 검토 완료

## 목표
월드 바닥을 큐브(`Ground/Grass` 블록 + `JobExperience/WorldGround` 마스크 셰이더)에서 **Unity Terrain**으로 바꾼다.
길·광장·마을 흙은 Terrain 레이어 페인팅(splatmap)으로, 잔디밭에는 Terrain Detail 풀을 심는다.
북동 연못(x 40, z 46, 반지름 8 원판)을 실제로 판 넓은 호수로 바꾸고, 남북으로 건너는 나무 다리를 놓는다.
모두 `WorldBuilder.Build`가 절차적으로 만든다 (다시 Build하면 같은 결과).

## 범위
- 수정할 파일:
  - `Assets/Editor/WorldBuilder.cs` (이 파일만)
- 새로 만들 파일: 없음 (에셋은 Build 실행 때 코드가 만든다)
- 건드리면 안 되는 것: `.unity`/`.prefab`/`.asset`/`.meta`, 런타임 스크립트(`Assets/_Project/Scripts`), 셰이더, `Packages/`. 다른 구역 빌드 함수(광장·트램폴린·하늘 탑·아레나 등)의 배치·수치.

## 재사용할 기존 코드 (모두 `WorldBuilder.cs`)
- `GroundMinX/MaxX/MinZ/MaxZ` (−70~70, −60~105): Terrain 크기·위치.
- `_groundShapes` + `PathStrip`/`GroundRect`/`GroundCircle`: 그대로 쓴다. 채널 0 길, 1 광장, 2 마을 흙. 부호 거리 계산은 `BakeGroundMask`의 루프를 그대로 옮긴다.
- `GroundTexture(string)`: 레이어 텍스처 (`Grass/Grass_lighted/Grass_lighted_up`, `Dirt/dirt_lighted/dirt_lighted_up`, `Dirt/dirt_lighted_rocks/dirt_lighted_rocks_up`, `Dirt/dirt_normal/dirt_normal_up`).
- `MaterialFolder`, `Mat`, `Block`, `Decor`, `Prim`, `Prop`, `Nature`, `HideRenderer`, `Range`, `InKeepOut`, `NatureKeepOut`.
- `Mat("World_Rail", new Color(0.35f, 0.38f, 0.45f))` 블록 → `ReplaceRailsWithFences`가 RPGPP 나무 울타리로 자동 교체한다 (다리 난간에 그대로 쓴다).
- `Assets/_Project/Scripts/World/FallZone.cs` — `FallZone.Size` (상자 안에 들어오면 마지막 체크포인트로 돌려보냄).
- 하늘 정원 가로등으로 쓰는 Daniel 화로 프리팹 경로 (`BuildSkyTower` 안에서 찾아 같은 경로·같은 방식으로 `Prop`).

## 설계

### 1. Terrain 바닥 (`BuildGround` 수정)
- `Block(ground, "Grass", ...)` 줄을 지우고 Terrain을 만든다. 둘레 울타리 블록 4개는 그대로.
- 상수 (바닥 텍스처 구역 근처에 둔다):
  ```csharp
  private const string TerrainFolder = "Assets/_Project/Art/Terrain";
  private const float TerrainBaseY = -3f;      // 높이 0 아래로 파려고 바닥을 내려 둔다 (지면 y 0 = 정규화 높이 0.5)
  private const float TerrainHeight = 6f;
  private const int TerrainHeightRes = 257;    // 140×165 m → 칸 약 0.6 m
  private const int TerrainSplatRes = 512;     // 칸 약 0.3 m (기존 땅 마스크와 같음)
  private const int TerrainDetailRes = 512;
  ```
- `TerrainData`: `{TerrainFolder}/WorldTerrain.asset`. 있으면 불러와 값만 갱신(GUID 유지), 없으면 `new TerrainData()` → `AssetDatabase.CreateAsset`. 폴더가 없으면 만든다.
  - `heightmapResolution = TerrainHeightRes`, `size = (GroundMaxX-GroundMinX, TerrainHeight, GroundMaxZ-GroundMinZ)`, `alphamapResolution = TerrainSplatRes`, `SetDetailResolution(TerrainDetailRes, 32)`, `baseMapResolution = 512`.
  - 높이: 모든 칸 `0.5f`(= 월드 y 0), 호수 안만 `LakeHeight`(아래 3절)로 판다. `SetHeights(0, 0, float[,])` (인덱스는 `[z, x]`).
- `TerrainLayer` 4개: `{TerrainFolder}/TL_Grass.terrainlayer`, `TL_Path`, `TL_Plaza`, `TL_Village` (있으면 갱신). `diffuseTexture` = 위 텍스처 순서대로, `tileSize` = 잔디 4, 길 3, 광장 5, 마을 4 (기존 `_TileSize`/`_PathTile` 등과 같은 값), `smoothness 0`, `metallic 0`. 레이어 순서 = 인덱스 0 잔디, 1 길, 2 광장, 3 마을 (URP Terrain Lit은 한 패스 4장, **5장 이상 금지**: Quest에서 패스가 늘어난다).
- 머티리얼: `{MaterialFolder}/World_Terrain.mat`, 셰이더 `Universal Render Pipeline/Terrain/Lit` (있으면 갱신).
- GameObject: `Terrain.CreateTerrainGameObject(data)`, 이름 `Terrain`, 부모 `Ground`, 위치 `(GroundMinX, TerrainBaseY, GroundMinZ)`.
  - `terrain.materialTemplate = World_Terrain`, `drawInstanced = true`, `heightmapPixelError = 5`, `basemapDistance = 1000`, `shadowCastingMode = Off`, `detailObjectDistance = TerrainGrassDistance`, `detailObjectDensity = TerrainGrassDensity`, `treeDistance = 0`.
  - Static 플래그: `ContributeGI | OccludeeStatic | OccluderStatic` (Terrain은 배칭 대상 아님).
- splatmap·detail은 모든 `PathStrip`/`GroundCircle` 등록이 끝난 뒤에 칠해야 하므로, `BakeGroundMask()` 호출 자리에서 새 `PaintTerrain()`을 부른다 (`Build`의 호출 순서 그대로, 이름만 교체). Terrain 참조는 정적 필드 `_terrain`에 두고 `Build` 시작에서 `null`로 초기화.

### 2. `BakeGroundMask` → `PaintTerrain`
- `BakeGroundMask`, `GroundMaskPath`, `GroundMaskSize`, `GroundMainMaterial` 상수와 PNG 쓰기·`World_GroundMain` 머티리얼 설정 코드를 지운다 (`GroundMat`·`GroundShader`는 하늘 정원 잔디·바깥 잔디가 계속 쓰므로 유지).
- splatmap (`float[TerrainSplatRes, TerrainSplatRes, 4]`): 칸 중심 월드 좌표 `p`마다
  1. 기존 루프로 채널 0~2 값을 구하되, 부호 거리에 노이즈를 더해 경계를 흔든다 (기존 셰이더 노이즈 대신):
     `distance += (Mathf.PerlinNoise(p.x * 0.3f + 11.3f, p.y * 0.3f + 7.1f) - 0.5f) * 1.4f;`
  2. 호수: `lake = LakeShoreMask(p)` (3절) 를 채널 2(마을 흙 = 호숫가 흙)에 `Max`로 합친다.
  3. `m = max(c0,c1,c2)`, `sum = c0+c1+c2`. 잔디 = `1 - m`, 레이어 i+1 = `sum > 0 ? c_i * m / sum : 0`. (합 1)
  - `SetAlphamaps(0, 0, map)` (인덱스 `[z, x, layer]`).
- 풀 detail (`int[TerrainDetailRes, TerrainDetailRes]`, 레이어 1개):
  - 칸 중심 `p`에서 잔디 가중치(해당 splat 칸의 레이어 0) ≥ 0.95 이고 `!InKeepOut(p3, 0.5f)` 이고 호수 밖(`LakeRatio(p) > 1.15f`)일 때만.
  - 무더기: `Mathf.PerlinNoise(p.x * 0.12f + 3.7f, p.y * 0.12f + 9.2f) > 0.42f` 이면 `1`, 아니면 `0` (칸당 1포기).
  - `DetailPrototype`: `renderMode = DetailRenderMode.GrassBillboard`가 아니라 **`DetailRenderMode.Grass`**, `prototypeTexture` = `Assets/Polytope Studio/Lowpoly_Environments/Sources/Textures/PT_Grass_01.png`, `minWidth 0.5 / maxWidth 0.9`, `minHeight 0.3 / maxHeight 0.55`, `noiseSpread 0.3`, `healthyColor (0.62, 0.78, 0.38)`, `dryColor (0.72, 0.74, 0.40)`, `useInstancing = false`.
  - `data.detailPrototypes = ...; data.SetDetailLayer(0, 0, 0, map)`. `wavingGrassStrength 0.25`, `wavingGrassAmount 0.3`, `wavingGrassSpeed 0.4`, `wavingGrassTint = Color.white`.
  - `PT_Grass_01.png` importer: `alphaIsTransparency = true`, `wrapMode = Clamp`, `mipmapEnabled = true` (다르면 `SaveAndReimport`).
  - 상수: `TerrainGrassDistance = 35f`, `TerrainGrassDensity = 0.7f` (Quest 성능 튜닝 지점, 주석으로 표시).
- 끝에 `EditorUtility.SetDirty(data)`.

### 3. 호수 (`BuildPond` → `BuildLake`, `Pond*` 이름 → `Lake*`)
- 상수 (`PondX/PondZ` 대체): `LakeX = 40f, LakeZ = 46f, LakeRadiusX = 16f, LakeRadiusZ = 11f, LakeDepth = 2f, LakeWaterY = -0.3f`.
- 공용 함수 (터레인 높이·칠하기·장식이 모두 같은 모양을 쓴다):
  ```csharp
  // 방향 θ에서 호숫가까지 거리: 타원 × 물결 모양 흔들림
  private static float LakeRadius(float angle)
  {
      var c = Mathf.Cos(angle) / LakeRadiusX; var s = Mathf.Sin(angle) / LakeRadiusZ;
      return 1f / Mathf.Sqrt(c * c + s * s) * (1f + 0.06f * Mathf.Sin(3f * angle + 0.8f) + 0.04f * Mathf.Sin(5f * angle + 2.1f));
  }
  // 1 = 호숫가, 1보다 작으면 호수 안
  private static float LakeRatio(Vector2 p) { var d = p - new Vector2(LakeX, LakeZ); return d.magnitude / LakeRadius(Mathf.Atan2(d.y, d.x)); }
  // 호숫가 점 (y 0), offset만큼 바깥
  private static Vector3 LakeShorePoint(float angleDeg, float offset)
  // 터레인 정규화 높이: 0.5에서 smoothstep(1, 0.6, r)만큼 LakeDepth 아래로
  private static float LakeHeight(Vector2 p) => 0.5f - LakeDepth / TerrainHeight * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.6f, LakeRatio(p)));
  // 호숫가·바닥 흙: r 1.12에서 0 → 0.97에서 1
  private static float LakeShoreMask(Vector2 p) => Mathf.InverseLerp(1.12f, 0.97f, LakeRatio(p));
  ```
  (`angle`은 라디안, x축 기준 `Atan2(z, x)`. `LakeShorePoint`는 도 단위를 받아 같은 규약으로 변환.)
- `BuildLake(parent, random)` (기존 `BuildPond` 자리, `BuildDecor`에서 호출):
  - 물: `Prim(Cylinder)` `Lake_Water`, 위치 `(LakeX, LakeWaterY, LakeZ)`, 크기 `(LakeRadiusX*2*1.2, 0.01, LakeRadiusZ*2*1.2)`, `World_GardenWater`, 충돌 없음 (호수 밖은 땅이 덮는다).
  - 기존 `Pond_Block` 원기둥 충돌은 없앤다. 대신 **호숫가 보이지 않는 벽**: 각도 0~360을 72등분, 이웃한 `LakeShorePoint(a, 0)` 두 점 사이에 BoxCollider만 있는 GameObject `Lake_Shore_{i}` (높이 1.2 m, 두께 0.3, 윗면 y 1.2). 다리 폭 안 구간(두 점 중 하나라도 `|x - LakeX| < BridgeWidth/2 + 0.3`)은 만들지 않는다.
  - **안전망**: `Lake_FallZone` + `FallZone`, 위치 `(LakeX, -1.85, LakeZ)`, `Size = (LakeRadiusX*2.5, 3, LakeRadiusZ*2.5)` (y −3.35~−0.35, 땅 위 플레이어는 걸리지 않음).
  - 테두리 바위 24개: `LakeShorePoint(i*15 ± 4, Range(0.2, 0.7))`, 기존 규칙 그대로 (3개마다 RPGPP 바위, 나머지 `PT_River_Rock_Pile_02`). 다리 양 끝 4 m 안(`|x - LakeX| < 3.5`)은 건너뛴다.
  - 풀 `PT_Grass_02` 5개: 각도 30, 120, 160, 210, 330, offset 1.2.
  - 게 통발: `LakeShorePoint(15, 1.4)`, 통나무 의자: `LakeShorePoint(185, 2.5)` (yaw 기존과 같게).
  - 피크닉(탁자 + 의자 4, 바구니, 꽃 `rpgpp_lt_flower_03`): 호수 서쪽 `picnic = LakeShorePoint(180, 6)`. 꽃 `rpgpp_lt_flower_01`은 `LakeShorePoint(330, 1.5)`.
  - 벤치 2개: 남쪽 `(LakeX ± 5.5, 0, z)`, z는 그 x에서 호숫가보다 2 m 바깥(남쪽) — `LakeShorePoint`로 그 방향 각도를 구해도 되고, 각도 250°/290° 점 + offset 2를 써도 된다. 호수 중심을 보게 (기존 `BenchYawOffset`).
  - 다리 (4절)와 길을 여기서 부른다.
- 길 (`PathStrip`, 땅 칠하기 채널 0):
  - 남쪽: `(15.5, 0, 28) → (41.5, 0, 28)`, `(LakeX, 0, 28) → (LakeX, 0, 32)` 폭 3.
  - 북쪽: `(LakeX, 0, 60) → (LakeX, 0, 64)`, `(15.5, 0, 64) → (41.5, 0, 64)` 폭 3 (x 14 복귀 길과 이어짐).
- `NatureKeepOut`: 기존 연못 줄을 `(LakeX - LakeRadiusX - 9f, LakeZ - LakeRadiusZ - 6f, LakeX + LakeRadiusX + 4f, LakeZ + LakeRadiusZ + 6f)` 로 바꾸고, 길 두 줄 `(13f, 26f, 43f, 30f)`, `(13f, 62f, 43f, 66f)` 를 추가.

### 4. 다리 (`BuildLakeBridge(Transform parent)`)
- 남북 방향, `x = LakeX`. 나무 판자 `RpgRoot/Exterior/Wood_path/rpgpp_lt_wood_path_01a` (모델 4.47 × 2.89 m, 두께 0.16, 피벗이 모서리라 **놓은 뒤 렌더러 합친 bounds 중심을 원하는 점으로 옮긴다**).
- 상수: `BridgePieces = 7`, `BridgePieceLength = 4.47f`, `BridgeWidth = 2.8f`, `BridgeDeckY = 0.16f` (윗면). 다리 길이 = 31.3 m, 중심 `(LakeX, 0, LakeZ)` → z 약 30.35 ~ 61.65 (양쪽 호숫가보다 3 m 이상 땅 위로 나옴).
- 판자 7장: 긴 변이 z를 따르게 yaw를 돌려(`Prop(..., solid: false)`), 각 장 bounds 중심 `(LakeX, BridgeDeckY - 0.08, z0 + (i + 0.5) * BridgePieceLength)`. 01a/01b 번갈아.
- 발판 충돌: `Block` `Bridge_Deck` 크기 `(BridgeWidth, 0.3, 길이)`, 윗면 y `BridgeDeckY`, `HideRenderer`.
- 난간: 양옆 `Block` `Bridge_Rail_W/E`, 재질 `Mat("World_Rail", ...)` (위 색 그대로), 크기 `(0.1, 1.1, 길이)`, 중심 x `LakeX ± (BridgeWidth/2 + 0.05)`, y `BridgeDeckY + 0.55` → `ReplaceRailsWithFences`가 울타리로 바꾼다.
- 기둥: 판자 이음마다(8줄) 양옆에 `Decor` `Bridge_Post_{i}_{W/E}` 0.22 × 1.9 × 0.22, 중심 y `BridgeDeckY - 0.95`, 재질 `Mat("World_BridgePost", new Color(0.36f, 0.25f, 0.16f))`. 땅 위에 있는 줄도 그대로 둔다(땅에 묻힘).
- 양 끝 바깥쪽(x `LakeX ± (BridgeWidth/2 + 0.6)`, 남·북 끝 z에서 1 m 안쪽 땅 위)에 하늘 정원 가로등과 같은 Daniel 화로 1개씩 (총 2개: 남쪽 동편, 북쪽 서편).

## 완료 조건
- [ ] 컴파일 오류 없음 (Codex는 확인 불가, 코드만)
- [ ] `WorldBuilder.cs` 외 파일 변경 없음
- [ ] `BakeGroundMask`·`GroundMaskPath`·`GroundMainMaterial` 사용처 없음, `GroundMat`은 남아 있음
- [ ] Terrain 레이어 4장, detail 프로토타입 1개
- [ ] 호수 모양(`LakeRatio`)을 높이·칠하기·벽·바위·풀 detail이 모두 같이 씀

## Claude Code가 할 확인
- `refresh_unity` → `read_console`(Error).
- MCP `WorldBuilder.Build(false)` 실행 → 콘솔 경고/오류, `Assets/_Project/Art/Terrain/` 에셋 생성 확인.
- 씬 확인: 길·광장·마을 흙 경계, 호수 깊이·물 높이, 다리 위 걷기(난간이 울타리로 바뀌었는지), 호숫가 벽, 풀 detail이 구역·길 위에 안 나는지, 아레나·트램폴린 바닥 z-fighting.
- Play: 다리 건너기, 호수에 빠지면 체크포인트 복귀.
- 쓰지 않게 된 `WorldGroundMask.png`·`World_GroundMain.mat` 삭제, CLAUDE.md 바닥·연못 설명 갱신.

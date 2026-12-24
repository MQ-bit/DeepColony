# 사운드 목록

작성 2026-12-22. 게임에 필요한 소리와 나는 순간을 정리한다. 효과음 36개와 음악 6곡이 게임에 들어 있다. 아직 없는 소리는 [아래](#아직-없는-소리)에 따로 적었다.

장면마다 게임 영상과 소리가 나는 시점은 [사운드 장면표](https://claude.ai/artifact/CpDfCoJLxPhGsazRSfdwf5)에서 보고, 나중에 넣은 소리는 [빠진 소리 고르기](https://claude.ai/artifact/7cS6i1BWB7xcqFKnPG2CFf)에서 본다(비공개 페이지라 만든 사람만 열 수 있다).

- 음악은 평시와 전투 두 상황에 3곡씩
- 순위: 1은 없으면 허전한 소리, 2는 있으면 좋은 소리, 3은 나중에 넣어도 되는 소리

## 게임에 넣은 방식

- `Ingame/Sound/SoundManager.cs`가 모든 소리를 맡는 싱글톤이다. 소리를 낼 곳에서 `SoundManager.Play(Sfx.Gun)`처럼 부른다. 경보, 방어 성공, 완공, 채굴 등급, 적 집결처럼 게임 상태로 알 수 있는 소리는 매니저가 직접 알아챈다.
- 효과음은 `Assets/05_Audio/Resources/Sfx/`에 있고 `Sfx` 이름과 파일 이름이 같다. 소리를 바꾸려면 같은 이름으로 파일을 덮어쓴다.
- 음악은 `Ingame/Sound/Playlist.cs`가 무작위로 튼다. 곡이 끝나거나 평시와 전투가 바뀔 때마다 방금 튼 곡이 아닌 곡을 고른다. 곡과 음량은 `SoundManager`의 `Calm`, `Battle`에 있다.
- M 키로 소리를 끄고 켠다. 설정은 저장된다.

| 소리 | 파일 | 원본 | 받은 곳(OpenGameArt) |
|---|---|---|---|
| 기관포 | Gun | ShootShort | 150 Combat Sound Effects |
| 본부 기본포 | HqGun | HeavyShot_01 | 150 Combat Sound Effects |
| 본부 포탄 명중 | ShellHit | explosionCrunch_002 | Kenney Sci-Fi Sounds |
| 레이저포 광선 | Laser | Laser Beam 3 | 150 Combat Sound Effects |
| 궤도 폭격 | Emergency | explosion1 | Explosions |
| 총력전 시작 | AllOut | powerup | Electricity Game Sound Pack |
| 레인저 사격 | Kestrel | laserRetro_004 | Kenney Sci-Fi Sounds |
| 가디언 사격 | Bastion | HeavyShot_02 | 150 Combat Sound Effects |
| 인페르노 화염 | Flame | thrusterFire_004 | Kenney Sci-Fi Sounds |
| 메카 파괴 | MechDown | explosionCrunch_001 | Kenney Sci-Fi Sounds |
| 러너 공격 | NibblerAttack | eat_03 | 80 CC0 creature SFX |
| 스피터 공격 | SpitterAttack | spit_01 | 80 CC0 creature SFX |
| 브루트 공격 | StomperAttack | lowFrequency_explosion_001 | Kenney Sci-Fi Sounds |
| 글라이더 공격 | FlapperAttack | sfx100v2_air_03 | 100 CC0 SFX #2 |
| 소형 사망 | SmallDeath | bug_02 | 80 CC0 creature SFX |
| 브루트 사망 | StomperDeath | monster_20 | 80 CC0 creture SFX #2 |
| 건설 주문 | Place | metal_slam_01 | 100 CC0 metal and wood SFX |
| 건설·강화 완료 | Built | confirmation_002 | Kenney Interface Sounds |
| 건물 파괴 | Collapse | explosionCrunch_000 | Kenney Sci-Fi Sounds |
| 업그레이드 구매 | Upgrade | powerUp2 | Kenney Digital SFX |
| 메카 출격 | MechOut | aircraftfactory.select | Sci-Fi RTS War Unit Sounds |
| 엔지니어 완성 | EngineerOut | sfx_08a | 60 CC0 Sci-Fi SFX |
| 본부 수리·칸 개척 성공 | Success | confirmation_003 | Kenney Interface Sounds |
| 철거 | Demolish | metal_sheet_03 | 100 CC0 metal and wood SFX |
| 본부 파괴(지금은 쓰지 않음) | HqDown | Earth Spell Impact 5 | 150 Combat Sound Effects |
| 침공 경보 | Alarm | alarm_0(세 번 이어 붙임) | Short alarm |
| 적 집결 경고 | Muster | horde_war_drums_by_william_hector(앞 3초) | Horde War Drums loop |
| 채굴 등급 상승 | RankUp | achievement | Achievement |
| 메카 돌파·혼성 편대 | Breakthrough | Healing Spell Impact 1 | 150 Combat Sound Effects |
| 지반 진동 | Quake | lowFrequency_explosion_000 | Kenney Sci-Fi Sounds |
| 방어 성공 | Win | jingles_NES12 | Kenney Music Jingles |
| 게임 오버 | GameOver | jingles_NES00 | Kenney Music Jingles |
| 버튼 클릭 | Click | select_001 | Kenney Interface Sounds |
| 명령 실패 | Fail | error_006 | Kenney Interface Sounds |
| 메카 선택 | Select | select_005 | Kenney Interface Sounds |
| 이동 명령 | Move | drop_002 | Kenney Interface Sounds |
| 평시 음악 | EndlessVoid, OuterSpace, SolarSail | 같은 이름. EndlessVoid와 SolarSail은 앞 2분 30초 | Endless Void, Outer Space Loop, Solar Sail |
| 전투 음악 | HunterClass, NeuralMalfunction, BruteForce | 같은 이름 | Hunter-class Lifeform, Neural Malfunction, Brute Force |

모두 CC0라 출처를 적지 않아도 된다. 효과음은 앞뒤 빈 곳을 자르고 음량을 맞췄다.

## 아직 없는 소리

- 박격포 발사: 본부 기본포 소리를 빌려 쓴다.
- 본부 파괴: 침공 경보 소리를 빌려 쓴다.
- 본부 피격, 전력 부족: 아직 고르지 않았다.
- 공격 명령: 넣지 않기로 했다.
- 채굴기 가동, 밤·낮 전환: 3순위라 나중에 정한다.

## 아군 전투

| 소리 | 순위 | 나는 때 | 느낌 | 장면표에서 볼 장면 |
|---|---|---|---|---|
| 기관포 | 1 | 0.14초마다, 강화하면 0.09초마다 | 짧고 가벼운 연사음 | 기관포 방어, 방어 성공 |
| 박격포 | 1 | 쏠 때 본부 포 소리, 8초마다 한 발 | 묵직한 한 발 | 박격포 방어 |
| 본부 기본포 | 1 | 0.75초마다 한 발 | 묵직한 한 발 | 기관포 방어, 본부 포와 본부 피격, 가디언 조종, 인페르노 조종, 본부 파괴와 게임 오버 |
| 포탄 명중 | 2 | 본부 포탄이 적에게 닿을 때 | 작은 폭발 | 기관포 방어, 본부 포와 본부 피격, 가디언 조종, 인페르노 조종, 본부 파괴와 게임 오버 |
| 궤도 폭격 | 1 | 목표 지점을 클릭한 순간 | 게임에서 가장 큰 폭발 | 궤도 폭격 |
| 레인저 사격 | 1 | 0.18초마다 | 기관포보다 얇은 총성 | 레인저 조종, 메카 파괴 |
| 가디언 사격 | 1 | 0.4초마다 | 둔탁한 총성 | 가디언 조종 |
| 인페르노 화염 | 1 | 공격하는 동안 이어짐 | 화염 방사, 반복 | 인페르노 조종 |
| 메카 파괴 | 1 | 메카 체력이 0이 될 때 | 금속 폭발 | 메카 파괴 |
| 레이저포 광선 | 1 | 광선을 쏘는 동안 이어짐 | 끊기지 않는 광선, 반복 | 레이저포 |
| 총력전 시작 | 1 | 총력전 버튼을 눌렀을 때 | 힘이 차오르는 신호 | 총력전 |

## 몬스터

| 소리 | 순위 | 나는 때 | 느낌 | 장면표에서 볼 장면 |
|---|---|---|---|---|
| 러너 공격 | 1 | 물 때마다 | 짧게 무는 소리 | 가디언 조종, 인페르노 조종, 러너, 본부 파괴와 게임 오버 |
| 스피터 공격 | 1 | 산성액을 뱉을 때 | 끈적하게 뱉는 소리 | 레인저 조종, 스피터, 메카 파괴, 건물 파괴, 본부 파괴와 게임 오버 |
| 브루트 공격 | 1 | 내려찍을 때 | 땅이 울리는 쿵 | 브루트, 메카 파괴 |
| 글라이더 공격 | 1 | 칼날을 쏠 때 | 날카로운 바람 소리 | 글라이더 |
| 소형 사망 | 1 | 러너, 스피터, 글라이더가 사라질 때 | 짧은 비명과 터짐 | 기관포 방어, 본부 포와 본부 피격, 레인저 조종, 가디언 조종, 인페르노 조종, 궤도 폭격, 러너, 스피터, 글라이더, 방어 성공, 본부 파괴와 게임 오버 |
| 브루트 사망 | 1 | 브루트가 죽을 때 | 낮고 긴 울음 | 브루트 |

## 기지

| 소리 | 순위 | 나는 때 | 느낌 | 장면표에서 볼 장면 |
|---|---|---|---|---|
| 건설 주문 | 1 | 건물 자리를 잡을 때 | 금속을 내려놓는 소리 | 채굴기 짓기 |
| 건설·강화 완료 | 1 | 공사가 끝날 때 | 밝은 기계음 | 채굴기 짓기 |
| 채굴기 가동 | 3 | 채굴기가 켜져 있는 동안 | 낮은 드릴음, 반복 | 평화로운 기지, 채굴기 짓기 |
| 철거 | 2 | 철거 버튼을 누를 때 | 해체음 | 철거와 칸 개척 |
| 엔지니어 완성 | 2 | 본부에서 엔지니어가 나올 때 | 가벼운 로봇 신호음 | 본부에서 할 일 |
| 메카 출격 | 2 | 메카 공장에서 메카가 완성될 때 | 무거운 기동음 | 메카 생산과 출격 |
| 업그레이드 구매 | 1 | 연구나 유닛 단계를 올렸을 때 | 짧게 올라가는 음 | 본부에서 할 일 |
| 본부 수리·칸 개척 성공 | 2 | 두 버튼이 성공했을 때 | 짧은 성공음 | 본부에서 할 일, 철거와 칸 개척 |
| 건물 파괴 | 1 | 몬스터가 건물을 부쉈을 때 | 무너지는 폭발 | 건물 파괴, 본부 파괴와 게임 오버 |
| 본부 파괴 | 1 | 처음 본부의 체력이 0이 될 때. 추가 본부는 건물 파괴 소리를 쓴다 | 침공 경보와 같은 경고음 | 본부 파괴와 게임 오버 |

## 알림

| 소리 | 순위 | 나는 때 | 느낌 | 장면표에서 볼 장면 |
|---|---|---|---|---|
| 침공 경보 | 1 | 경보가 시작될 때. 전투가 90초를 넘기면 전투 중에도 다시 울린다 | 사이렌 | 경보와 침공 시작 |
| 본부 피격 | 2 | 본부 체력이 줄 때, 3초에 한 번까지 | 경고음 | 기관포 방어, 본부 포와 본부 피격, 가디언 조종, 본부 파괴와 게임 오버 |
| 방어 성공 | 1 | 침공의 마지막 적이 사라질 때 | 짧은 승리음 | 방어 성공 |
| 게임 오버 | 1 | 모든 건물이 부서질 때 | 가라앉는 음 | 본부 파괴와 게임 오버 |
| 채굴 등급 상승 | 1 | 채굴 등급이 오를 때 | 밝은 축하음 | 업그레이드와 채굴 등급 |
| 메카 돌파·혼성 편대 | 1 | 돌파나 혼성 편대를 이룰 때 | 업그레이드보다 크고 특별한 소리 | 메카 돌파와 혼성 편대 |
| 적 집결 경고 | 2 | 적이 모이기 시작할 때, 침공마다 한 번 | 불길한 예고음 | 적 집결 |
| 지반 진동 | 2 | 재난이 시작될 때 | 낮은 땅울림 | 지반 진동 |
| 전력 부족 | 2 | 전력이 모자라 시설이 꺼질 때 | 전원이 꺼지는 소리 | 밤과 전력 부족 |
| 밤·낮 전환 | 3 | 밤이나 낮으로 바뀔 때 | 은은한 음 | 밤과 전력 부족 |

## 조작

| 소리 | 순위 | 나는 때 | 느낌 | 장면표에서 볼 장면 |
|---|---|---|---|---|
| 버튼 클릭 | 1 | 화면의 버튼을 누를 때 | 짧은 클릭 | 채굴기 짓기, 본부에서 할 일, 메카 생산과 출격, 철거와 칸 개척, 궤도 폭격 |
| 명령 실패 | 1 | 광물 부족 등으로 거절될 때 | 낮은 오류음 | 채굴기 짓기 |
| 메카 선택 | 2 | 메카를 클릭하거나 드래그로 고를 때 | 가벼운 신호음 | 레인저 조종, 가디언 조종, 인페르노 조종 |
| 이동 명령 | 2 | 땅을 우클릭할 때 | 짧은 응답음 | 레인저 조종, 가디언 조종, 인페르노 조종 |
| 공격 명령 | 2 | 적을 우클릭할 때 | 이동보다 강한 응답음 | 레인저 조종, 가디언 조종, 인페르노 조종 |

## 배경음악

| 소리 | 순위 | 나는 때 | 느낌 | 장면표에서 볼 장면 |
|---|---|---|---|---|
| 평시 음악 | 1 | 채굴과 정비 시간 | 잔잔한 우주 앰비언트 | 평화로운 기지, 채굴기 짓기, 본부에서 할 일, 메카 생산과 출격, 철거와 칸 개척, 지반 진동, 밤과 전력 부족, 경보와 침공 시작, 방어 성공 |
| 전투 음악 | 1 | 경보부터 침공이 끝날 때까지 | 긴장감 있는 리듬 | 침공 장면 전부, 방어 성공, 본부 파괴와 게임 오버 |

## 넣을 때 지킬 점

- 연사음은 동시에 나는 개수를 제한한다. 기관포가 여러 대여도 몇 발만 들려준다.
- 자주 나는 전투음은 음높이를 조금씩 바꾼다. 그래도 단조로우면 비슷한 소리를 2~4개 섞는다.
- Web 빌드의 Audio Mixer는 음량 조절만 된다. 울림 같은 효과는 음원 파일에 미리 넣는다.
- 브라우저 정책 때문에 첫 클릭 전에는 소리가 나지 않을 수 있다.
- 음원은 CC0를 우선한다. Kenney와 OpenGameArt의 CC0 팩부터 찾는다.
- 걷는 소리, 엔지니어가 돌 캐는 소리, 결정 획득음은 너무 자주 나서 넣지 않는다.

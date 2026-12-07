# 장면별 입력 (Unity 화면 좌표, 시각 = 장면 안 초). 버튼 좌표는 1579x888 Game 창 기준.
$FILL = @(62, 450); $BRUSH = @(62, 595); $UNDO = @(62, 253); $DECO = @(62, 659); $PAINT = @(62, 702)
$C = @{ sky = @(804, 90); skin = @(718, 47); black = @(1060, 90); red = @(590, 90); pink = @(975, 90); yellow = @(676, 90); blue = @(847, 90); orange = @(633, 90); green = @(761, 90); brown = @(1018, 90); white = @(590, 47) }
function ClickAt($xy, $t) { [Drv]::At($t); [Drv]::Click($xy[0], $xy[1], 380) }

function Scene_S2_1 {
    [Drv]::Jump(1150, 420)
    ClickAt $FILL 0.8
    ClickAt $C.sky 1.8
    ClickAt @(789, 455) 2.9       # 몸통
    ClickAt $C.skin 3.9
    ClickAt @(789, 650) 4.8       # 머리
    [Drv]::At(6.1); [Drv]::Move(250, 800, 700)   # 왼쪽 위 '학생 7' 쪽으로
}

function Scene_S2_2 {
    [Drv]::Jump(300, 440)
    [Drv]::At(0.4); [Drv]::Down(1)
    [Drv]::Move(1500, 440, 3600)          # 1200px = 한 바퀴
    [Drv]::At(4.3); [Drv]::Up(1)
    [Drv]::At(4.7); [Drv]::Move(789, 655, 700)   # 얼굴로
    [Drv]::At(5.9); [Drv]::Wheel(5, 260)
    if ($script:DryStop) { return }
    ClickAt $BRUSH 7.3
    ClickAt $C.black 7.8
    ClickAt @(39, 305) 8.3                # 작은 붓
    [Drv]::At(8.9); [Drv]::Move($EYE_L[0], $EYE_L[1], 450); [Drv]::Down(); [Drv]::Move($EYE_L[0], $EYE_L[1] - 26, 300); [Drv]::Up()
    [Drv]::At(9.9); [Drv]::Move($EYE_R[0], $EYE_R[1], 450); [Drv]::Down(); [Drv]::Move($EYE_R[0], $EYE_R[1] - 26, 300); [Drv]::Up()
    [Drv]::At(10.9); [Drv]::Move($EYE_R[0] + 120, $EYE_R[1] - 60, 300)
}

function Scene_S2_3 {
    [Drv]::Jump(1150, 420)
    ClickAt $FILL 0.3
    ClickAt $C.blue 0.9
    ClickAt @(752, 320) 1.5               # 오른쪽 다리
    ClickAt @(826, 320) 2.2               # 왼쪽 다리
    ClickAt $BRUSH 3.2
    ClickAt $C.yellow 3.65
    ClickAt @(39, 305) 4.05               # 작은 붓
    [Drv]::At(4.5); [Drv]::Move(752, 495, 300); [Drv]::Down()
    [Drv]::Move(766, 440, 170); [Drv]::Move(780, 495, 170); [Drv]::Move(796, 440, 170); [Drv]::Move(810, 495, 170); [Drv]::Move(824, 440, 170); [Drv]::Up()
    [Drv]::At(6.1); [Drv]::Move(760, 690, 250); [Drv]::Down()   # 실수로 크게 그음 (몸 위에서 시작해야 회전이 안 됨)
    [Drv]::Move(815, 640, 150); [Drv]::Move(768, 600, 150); [Drv]::Move(805, 540, 150); [Drv]::Move(768, 480, 150); [Drv]::Move(815, 420, 150); [Drv]::Up()
    [Drv]::At(7.3); [Drv]::Move(1050, 300, 500)
    [Drv]::At(8.9); [Drv]::Ctrl([char]'Z')       # 되돌리기
}

function Scene_S2_4 {
    [Drv]::Jump(1150, 420)
    ClickAt $DECO 0.3
    ClickAt @(1427, 664) 1.2              # 안경
    ClickAt @(1427, 716) 2.3              # 모자 (선택된 채로 화살표가 나옴)
    [Drv]::At(3.4); [Drv]::Move(789, 812, 700)
    [Drv]::At(4.7); [Drv]::Down(); [Drv]::Move(789, 850, 650); [Drv]::Move(789, 826, 500); [Drv]::Up()   # 초록 화살표로 위아래
    [Drv]::At(6.6); [Drv]::Move(1150, 420, 600)
}

function Scene_S2_8 {
    [Drv]::Jump(1150, 420)
    ClickAt $FILL 0.4
    ClickAt $C.red 0.9
    ClickAt @(652, 517) 1.5               # 오른팔
    ClickAt @(926, 517) 2.2               # 왼팔
    ClickAt $BRUSH 3.5
    ClickAt $C.white 3.95
    ClickAt @(62, 305) 4.35               # 보통 붓
    [Drv]::At(4.8); [Drv]::Move(732, 300, 300); [Drv]::Down(); [Drv]::Move(772, 300, 350); [Drv]::Up()
    [Drv]::At(5.6); [Drv]::Move(806, 300, 250); [Drv]::Down(); [Drv]::Move(846, 300, 350); [Drv]::Up()
    [Drv]::At(6.4); [Drv]::Move(1150, 420, 500)
    ClickAt $DECO 7.2
    ClickAt @(1490, 767) 7.9              # 스캔 탭
    ClickAt @(1348, 692) 8.6              # 공룡 (스캔 첫 칸)
    ClickAt @(622, 108) 9.3               # 회전 (E)
    # 고리는 따라가기만 한다 (누르지 않음). 실제 회전은 녹화 직전에 건 MCP 타임라인이 9.8~12초에 돌린다 (README "색칠 앱 녹화")
    [Drv]::At(9.8); [Drv]::Move(506, 557, 300)
    [Drv]::Move(530, 575, 150); [Drv]::Move(570, 583, 200); [Drv]::Move(610, 575, 200); [Drv]::Move(634, 557, 150)   # 파란 고리
    [Drv]::At(11.1); [Drv]::Move(610, 485, 250); [Drv]::Move(570, 485, 200); [Drv]::Move(530, 485, 200)   # 초록 고리
    [Drv]::At(12.1); [Drv]::Move(1150, 420, 500)
}

function Scene_S2_5 {
    [Drv]::Jump(1150, 420)
    ClickAt @(1467, 841) 0.6              # 완료
    ClickAt @(789, 322) 1.7               # 별명 칸
    [Drv]::At(2.3); [Drv]::Type([string]([char]0xBBFC) + [string]([char]0xC218), 350)   # 민수
    [Drv]::At(3.3); [Drv]::Move(960, 300, 500)
    ClickAt @(881, 217) 4.3               # 보내기
    [Drv]::At(5.6); [Drv]::Move(1150, 300, 700)
}

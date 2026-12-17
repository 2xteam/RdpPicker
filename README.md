# RdpPicker

원격 데스크톱(mstsc) 접속할 때 쓸 모니터를 그림으로 골라서 들어가는 런처.

## 사용법

- `RdpPicker.exe` 실행 → 지금 PC 모니터가 실제 배치대로 그려진다(번호·해상도).
- **왼쪽 클릭**: 모니터 켜기/끄기. **오른쪽 클릭**: ★ 주 모니터(원격 작업표시줄 위치) 지정 — 선택된 모니터 중 하나여야 하고, `selectedmonitors` 맨 앞에 들어간다.
- 접속 대상: 드롭다운에서 저장된 `.rdp`(문서·바탕화면 폴더, "찾아보기…"로 추가한 것) 또는 "(주소 직접 입력)".
- **접속**: `Documents\Default.rdp`의 모니터 줄(`use multimon`·`selectedmonitors`·`screen mode id`·`winposstr`)만 고른 값으로 바꾸고(처음 한 번 `Default.rdp.bak` 백업) 파일 인자 없이 `mstsc /v:<주소>`로 연다. 주소는 고른 `.rdp`의 `full address`(또는 직접 입력). 임시 .rdp·서명은 더 쓰지 않는다.
  - 2개 이상: `use multimon:i:1` + `selectedmonitors:s:<주,나머지...>`
  - 1개: `use multimon:i:0` + 전체화면 + `winposstr`로 그 모니터에 창을 놓아 그 모니터에서 전체화면이 되게 함(안 맞으면 알려줘).
- 고른 모니터가 서로 붙어 있지 않으면 빨간 경고가 뜬다.
- **처음 설정** 버튼(한 번만): 자체 서명 인증서(CN=RdpPicker, 내 계정 전용)를 만들어 내 계정의 신뢰할 수 있는 루트·게시자에 등록한다(윈도우가 루트 등록을 물으면 예). 이후 접속 때마다 임시 .rdp(원본 아님)를 dpsign.exe로 서명 → 경고창 게시자가 알 수 없는 게시자 대신 RdpPicker로 뜬다. 관리자 권한 불필요. 완전히 안 뜨게 하려면 관리자 권한으로 HKLM 정책 ...\Windows NT\Terminal Services\TrustedCertThumbprints에 지문 등록이 필요하다.
- **mstsc 번호 보기** 버튼: `mstsc /l`을 띄워 번호를 눈으로 대조.
- 설정(마지막 .rdp·주소·모니터·주 모니터)은 `%APPDATA%\RdpPicker\settings.json`. 비밀번호는 다루지 않음(mstsc/자격 증명 관리자).

## 모니터 번호 근거

번호는 0부터, `Screen.AllScreens` 순서. 이 PC(3대)에서 `mstsc /l` 결과와 직접 대조해 일치 확인:
`0: 1920x1200 (0,0)` / `1: 1920x1080 (-1920,0)` / `2: 1920x1080 (-3840,0)` = 앱의 0·1·2와 같은 좌표.
다른 배치(모니터 추가·순서 변경)에서는 다를 수 있으니 의심되면 "mstsc 번호 보기"로 확인.

## 빌드

`build.cmd` (윈도우 기본 csc.exe, 추가 설치 없음).
테스트용 옵션: `--make <.rdp 또는 주소> <id,id,...> <출력경로>`(임시 .rdp만 만들고 종료), `--shot <png>`.

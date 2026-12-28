# 판다리아 통합 런처

**EmuCoach Premium 8.1**　·　판다리아 5.4.8 (18414)　·　Windows x64

한국어로 서버와 게임을 설정하고 실행하는 Windows 런처입니다. 네 가지 구성요소의 정식 릴리즈를 확인하고, 이미 설치한 항목을 자동으로 갱신합니다.

[**최신 런처 다운로드**](https://github.com/hilch1981-prog/emucoach-pandaria-launcher/releases/latest)　·　[변경 기록](https://github.com/hilch1981-prog/emucoach-pandaria-launcher/releases)　·　[소스 빌드](0_소스와%20빌드%20안내.md)

![판다리아 통합 런처의 서버 제어 화면](docs/launcher.png)

## 처음 사용하기

1. 릴리즈에서 **PandariaLauncher-EmuCoach-8.1-v…zip**을 받아 쓰기 가능한 로컬 폴더에 풉니다. ZIP 안의 **사용 안내.html**에는 설치와 복구 설명이 들어 있습니다.
2. **판다리아 통합 런처.exe**를 실행합니다. 기존 설치라면 `MOPPREMIUM`을 선택합니다. 새 설치라면 서버 자료 두 개와 설치 상위 폴더를 지정합니다.
3. **통합 설치 → 클라이언트**에서 게임을 연결합니다. 영문판에 한국어 화면과 음성을 적용할 때는 보유한 같은 빌드의 `Data/koKR`가 필요합니다.
4. **빠른 설치 → 설치 후 시작**을 누릅니다. DB·로그인·월드가 모두 온라인이면 **게임 시작**을 누르세요.
5. 종료할 때는 게임을 먼저 닫고 **서버 끄기**를 누르세요. 창만 닫으면 서버는 계속 실행됩니다.

기존 3.0 런처는 이 버전으로 한 번 교체하세요. 새 실행 파일의 이름을 유지하면 이후 런처도 자동 갱신됩니다. 이미 가동 중인 서버는 시작 시 감지합니다.

## GitHub 업데이트

메인 화면의 **업데이트** 또는 **Ctrl + U**에서 설치 버전과 최신 버전, 변경 내용을 확인할 수 있습니다.

| 구성요소 | 적용 방식 |
| --- | --- |
| [통합 런처](https://github.com/hilch1981-prog/emucoach-pandaria-launcher/releases/latest) | 백업 후 런처 창만 다시 엽니다. 새 버전이 시작되지 않으면 이전 파일로 복구합니다. |
| [GM 미니바](https://github.com/hilch1981-prog/emucoach-gm-addon/releases/latest) | 게임이 종료되면 GM 애드온을 갱신합니다. |
| [봇 대화](https://github.com/hilch1981-prog/emucoach-botchat-kr/releases/latest) | 게임이 종료되면 BotChatKR을 갱신합니다. |
| [통합 한글 패치](https://github.com/hilch1981-prog/emucoach-korean-patch/releases/latest) | 게임과 서버가 꺼진 뒤 번역을 적용합니다. DB를 변경할 때 원본을 먼저 백업합니다. |

- 자동 확인은 기본으로 켜집니다. 실행할 때와 약 1시간마다 공개된 정식 릴리즈를 확인합니다. 새로고침으로 바로 확인할 수도 있습니다.
- 자동 적용은 기존 설치에만 수행합니다. 새 애드온을 처음 받을 때는 직접 선택하세요. 자동 업데이트가 필요하면 게임과 서버를 종료하고 런처를 열어 두세요.
- 각 저장소의 서명된 `EmuCoach-8.1.update`와 해당 버전의 ZIP을 사용합니다. 배포 대상을 확인하고 서명, 파일 길이, SHA-256, 내부 경로와 파일 목록을 검사합니다.
- GitHub 계정이나 토큰은 필요하지 않습니다. 네트워크가 끊기면 검증된 보관본 또는 내장된 기본 자료를 사용합니다. 사용자의 계정, DB와 설정을 업로드하지 않습니다.
- 기존 파일과 DB 백업은 서버 폴더의 `KO_Patch/backup`에 저장됩니다. 복구 절차는 ZIP의 HTML 안내서를 확인하세요.

![GitHub 업데이트 화면](docs/updates.png)

## 설치 요구 사항

Windows x64와 .NET Framework 4.8을 권장합니다. 서버 7z는 설치된 7-Zip 또는 Windows tar를 사용합니다. 서버와 클라이언트 본체, MPQ, 모델 및 개인 자료는 포함하지 않습니다. 사용 권한이 있는 자료로 설치하세요.

월드 서버는 해당 빌드의 `worldserver_patched.exe`만 실행합니다. 다른 배포본의 실행 파일이나 서버 DB를 섞지 마세요.

## 개발과 관리

`1_빌드.bat`로 빌드합니다. `2_자동검사.bat`는 설치 경로와 기본 동작을 검사하며 `3_GitHub검사.bat`는 공개 릴리즈 네 개를 별도 폴더에 받아 검증합니다. [배포 절차](publisher/README.md)는 유지 관리자용입니다.

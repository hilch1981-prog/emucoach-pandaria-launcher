# 정식 릴리즈 발행

이 디렉터리는 유지 관리자용입니다. 일반 사용자는 설치 ZIP을 실행하면 됩니다.

## 준비

Windows PowerShell 5.1, Git과 최신 GitHub CLI가 필요합니다. 각 저장소의 main 브랜치에 변경을 반영하고 올바른 계정으로 인증했는지 확인합니다. 비공개 키는 저장소 밖에 보관합니다. 서명 파일은 최초 발행자의 Windows 사용자에 연결된 DPAPI 보호 형식입니다. 배포 도구는 공개 키와 일치할 때만 서명합니다.

| 선택 | 저장소 | 버전과 내용 |
| --- | --- | --- |
| `launcher` | emucoach-pandaria-launcher | launcher/Launcher.cs의 AssemblyVersion과 AssemblyFileVersion을 함께 높이고 사용 안내.html을 갱신한 뒤 1_빌드.bat를 실행합니다. |
| `gm` | emucoach-gm-addon | GMminibar-LoA/GMminibar-LoA.toc의 Version을 높입니다. Lua 파일은 TOC 순서로 묶습니다. |
| `chat` | emucoach-botchat-kr | BotChatKR/BotChatKR.toc의 Version을 높입니다. |
| `control` | emucoach-bot-control-kr | MoP_BotControl_KR/MoP_BotControl_KR.toc의 Version을 높이고 런처 내장본과 대조합니다. |
| `ko` | emucoach-korean-patch | 기존 릴리즈보다 높은 세 자리 버전을 지정합니다. 업데이트는 아래의 규칙을 따릅니다. |

## 새 번역과 월드 DB 오류 수정을 넣는 방법

[월드 DB 오류 수정 파일 작성과 복구 안내](https://github.com/hilch1981-prog/emucoach-korean-patch/blob/main/DB-수정-안내.md)

1. 추가 번역은 `sql/updates/0001_text_quest.sql`, 월드 DB의 오류 수정은 `sql/updates/0002_dbfix_item.sql`처럼 한 파일씩 추가합니다. 네 자리 번호를 계속 높이고 기존 번호의 이름·내용을 변경하거나 삭제하지 마세요.
2. UTF-8로 작성하고 world DB에서 반복 실행해도 동일한 결과가 나오는 SQL만 넣습니다. 새로운 번호와 SHA-256이 `world.pandaria_ko_updates`에 남습니다. 기존 자료를 처음 설치할 때와 기존 자료를 갱신할 때 모두 적용됩니다.
3. 설정 양식에는 값 없이 키와 한글 설명만 둡니다. DB 접속 정보·계정·이용자 데이터·개별 수정 SQL은 릴리즈에 포함하지 않습니다. 봇 운영 기능은 기존 서버에서 강제 재적용하지 않습니다.
4. 시험용 DB와 클라이언트에서 초기 설치·갱신·재실행을 검사합니다. DB 패치 실패 시 최신 백업의 복구 목록을 먼저 확인하세요.

서명 도구와 런처가 `setup/WorldDataFix.cs`의 공통 규칙으로 DB 수정문을 점검합니다. 3.1.1 이상에서는 선택적으로 `-- verify: SELECT …` 검증문을 한 줄 넣을 수 있습니다. 서버가 꺼져 있을 때 MyISAM과 InnoDB를 함께 백업하고, 오류 시 수정 전 전체 사본으로 복구합니다. 소스의 `publisher`와 `setup`을 함께 보관하세요.

DB 수정만 바뀌는 경우에도 한글 패치 버전을 높이고 `-Component ko`로 게시합니다. 번역이나 SQL은 커밋만으로 배포되지 않습니다. 서명과 SHA-256을 확인할 수 있는 정식 릴리즈여야 합니다. 새 릴리즈를 올릴 때 기존 번호의 이름·내용이 바뀌거나 파일이 빠져 있으면 게시를 중단합니다.

## 서명과 게시

먼저 GitHub에 해당 구성요소의 변경 내용을 커밋하고 푸시합니다. 변경 파일, 설명, 버전, 해시를 확인하세요. 아래 예시는 봇 대화 애드온의 다음 버전을 준비할 때 사용합니다. 예시 경로와 버전을 실제 값으로 바꾸세요.

```powershell
$settings = @{
  Component = 'chat'
  Version = '5.1.2'
  Repository = 'D:\Projects\emucoach-botchat-kr'
  SigningKey = 'D:\Protected\EmuCoach81.dpapi'
  Output = 'D:\Publish'
}
.\publisher\Release.ps1 @settings
```

첫 명령은 로컬 파일만 만듭니다. 패키지 구성과 내용을 검토했다면 별도 릴리즈 설명 파일을 지정하여 게시합니다.

```powershell
.\publisher\Release.ps1 @settings -Notes 'D:\Publish\release-notes.md' -Publish
```

새 DB 수정이 특정 런처 기능에 의존한다면 해당 `NNNN_dbfix_*.sql` 파일에 `-- requires-launcher: 3.5.4`처럼 세 자리 최소 버전을 한 번 표시하세요. 기존 0002는 내용과 해시를 유지하며 3.4.5를 요구합니다. 발행기는 필요한 런처가 공개되었는지 먼저 확인합니다. 이 표기를 읽는 기능은 3.5.4부터 지원하므로 구버전의 안전성은 별도로 확인하세요.

런처를 안내할 때는 [항상 최신 ZIP을 받는 주소](https://github.com/hilch1981-prog/emucoach-pandaria-launcher/releases/latest/download/PandariaLauncher-EmuCoach-8.1.zip)를 사용하세요. 버전명 ZIP과 고정 이름 ZIP의 내용 및 SHA-256은 같습니다. 자동 업데이트는 서명한 버전별 이름을 계속 사용합니다.

도구는 main의 커밋과 패키지를 대조하고, 초안에 올린 모든 파일을 서버가 보고한 크기·SHA-256과 비교합니다. 검증이 끝나면 정식 릴리즈로 공개하고 Latest로 지정합니다. 이미 발행한 버전을 대체할 수 없습니다. GitHub CLI가 너무 오래되어 asset digest를 읽지 못하면 검증 단계에서 멈춥니다.

## 런처에서 갱신되는 조건

- 태그는 `emucoach-8.1-vX.Y.Z`입니다. 안정 버전 전용 저장소의 Latest에 `EmuCoach-8.1.update`, 버전명이 포함된 ZIP, `SHA256SUMS.txt`가 함께 있어야 합니다.
- 매니페스트는 제품, 빌드, 구성요소, 세 자리 버전, 파일명, 길이, SHA-256을 LF로 구분한 ASCII 본문에 RSA-3072 SHA-256 서명을 추가한 형식입니다. 파일 주소는 런처에서 지정된 GitHub 저장소와 태그로 구성합니다.
- 런처는 커밋만 올라오거나 초안·시험 릴리즈가 생성되어도 갱신하지 않습니다. GitHub에서 ZIP만 직접 교체해도 정상적인 서명을 확인할 수 없습니다.
- 공개된 뒤 다른 PC에서 `3_GitHub검사.bat`로 배포본을 검사하거나 런처에서 `Ctrl+U → 새로고침`을 누르세요.
- 키를 잃으면 이미 설치된 런처에 새 키를 자동 신뢰시키지 않습니다. 새 공개 키가 들어간 런처를 별도로 검증해 수동으로 설치해야 합니다.

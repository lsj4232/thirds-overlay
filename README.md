# 삼분할 격자 (Thirds Overlay)

영상 위에 투명한 삼분할 격자를 띄워 구도를 확인하는 Windows 앱입니다. 작은 조작창에서 내부 격자 선의 색상, 굵기, 불투명도를 바꿀 수 있습니다.

## 사용법

1. `ThirdsOverlay.exe`를 실행하고 **영역 지정**을 누릅니다.
2. 검은 여백을 제외한 영상 영역을 한 모서리에서 반대쪽 모서리까지 드래그합니다.
3. 격자 선을 끌어 위치를 옮기거나, 파란 손잡이를 끌어 크기를 조절합니다.
4. **고정**을 누르면 격자 선 위에서도 아래의 영상 창을 클릭할 수 있습니다. 조작창을 최소화해도 격자는 표시됩니다.

| 단축키 | 동작 |
| --- | --- |
| `Esc` | 영역 지정 취소 |
| `Ctrl+Shift+F9` | 격자 표시 전환 |
| `Ctrl+Shift+F10` | 격자 고정 전환 |

영상 창을 이동하거나 크기를 바꾸면 영역을 다시 지정하세요. 마지막 영역과 설정은 앱을 다시 실행할 때 복원됩니다.

## 소스에서 빌드

Windows의 .NET Framework 4.8과 Windows PowerShell을 사용합니다. 프로젝트 폴더에서 다음 명령을 실행하세요.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
```

빌드 결과는 프로젝트 폴더에 생성됩니다. 다른 폴더로 옮길 때는 `ThirdsOverlay.exe`와 `ThirdsOverlay.exe.config`를 함께 옮기세요.

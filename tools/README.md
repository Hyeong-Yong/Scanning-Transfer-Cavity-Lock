# 새 PC 개발 환경

제조사에 묶이지 않는 펌웨어 개발 환경 설치 도구다. ST, NXP, TI, AMD Zynq PS 와 J-Link 를 같은 방법으로 준비한다.

## Windows

```powershell
git clone https://github.com/Hyeong-Yong/Scanning-Transfer-Cavity-Lock.git
cd Scanning-Transfer-Cavity-Lock
powershell -ExecutionPolicy Bypass -File tools\setup_windows.ps1
```

이 프로젝트에 필요한 것을 설치하고 펌웨어와 PC 모니터를 한 번 빌드한다. Git 이 아직 없으면 저장소를 zip 으로 받아 풀어도 된다. winget 이 관리자 권한을 물을 수 있다.

다른 제조사는 그룹 이름을 붙인다.

```powershell
powershell -ExecutionPolicy Bypass -File tools\setup_windows.ps1 nxp jlink -NoBuild
powershell -ExecutionPolicy Bypass -File tools\setup_windows.ps1 all -NoBuild
```

여러 번 실행해도 된다. 있는 것은 건너뛴다. 끝나면 VSCode 와 터미널을 새로 연다.

> 설치 중 winget 패키지와 ST 번들의 사용권에 동의한 것으로 처리한다. ST 번들의 사용권은 `cube bundle license <이름>` 으로 볼 수 있다.

## 점검만

```bash
python tools/setup_tools.py            # 무엇이 있고 없는지만 본다
python tools/setup_tools.py --list     # 그룹 목록
python tools/setup_tools.py --build    # 이 프로젝트 빌드
```

Linux 와 macOS 는 `python3 tools/setup_tools.py --install` 을 쓴다. 툴체인과 OpenOCD 는 받아서 풀고, 나머지는 설치 명령을 알려 준다.

## 그룹

| 그룹 | 자동 설치 | 직접 설치 (페이지를 열어 준다) |
|---|---|---|
| 공통 (항상) | Git, CMake, Ninja, Arm GNU Toolchain 15.2.Rel1, OpenOCD 0.12.0-7, VSCode, `cpptools`, `cortex-debug` | |
| `stm32` | STM32CubeIDE for VSCode 확장, 프로젝트 `.settings` 에 적힌 버전의 ST GCC, CubeProgrammer, ST-LINK GDB 서버 | |
| `jlink` | SEGGER J-Link | |
| `nxp` | MCUXpresso for VSCode 확장 | LinkServer (MCU-Link, LPC-Link2) |
| `ti` | | Code Composer Studio (XDS110), UniFlash |
| `zynq` | | Vitis Embedded (Zynq-7000, Cortex-A9) |
| `zynqmp` | `aarch64-none-elf` GCC | Vitis Embedded (Zynq UltraScale+, Cortex-A53) |
| `dotnet` | .NET SDK 10 | |

오른쪽 도구는 winget 에 없고 제조사 사이트에서 받아야 한다. 설치한 뒤 다시 실행하면 찾아낸다.

zip 도구는 `C:\Dev\Tools` 에 푼다. 이미 있으면 다른 프로젝트와 함께 쓴다. 바꾸려면 `-ToolsDir D:\tools` 를 준다.

## 컴파일러와 프로브

| 대상 | 컴파일러 | 제조사 프로브 | J-Link |
|---|---|---|---|
| STM32 | `arm-none-eabi` | ST-LINK | 가능 |
| NXP LPC, i.MX RT, MCX | `arm-none-eabi` | MCU-Link, LPC-Link2 | 가능 |
| TI MSPM0 | `arm-none-eabi` | XDS110 | 가능 |
| TI C2000, MSP430 | CCS 에 든 TI 컴파일러 (Arm 이 아니다) | XDS110, MSP-FET | 확인하지 않음 |
| Zynq-7000 PS | `arm-none-eabi` (`-mcpu=cortex-a9`) | AMD 케이블 | 가능 (장치 이름을 정확히 고른다) |
| Zynq UltraScale+ PS | `aarch64-none-elf` | AMD 케이블 | 확인하지 않음 |

## 이 프로젝트 (STM32H747I-DISCO)

- 보드의 ST-LINK USB 는 **CN2** 다.
- VSCode 에서 `Firmware` 폴더를 열고 `CM7_Debug` 로 디버그한다.
- 레지스터 뷰용 SVD 는 설치할 때 `Firmware/tools/svd/` 에 받는다.
- 명령줄 빌드는 `--build` 를 쓰면 VSCode 와 같은 ST GCC 14.3.1 로 빌드한다. 공통 툴체인 15.2 로도 빌드된다.

## 다른 프로젝트에서 쓰기

`tools` 폴더를 복사하고 `project.json` 만 고친다.

| 항목 | 뜻 |
|---|---|
| `groups` | 그룹을 적지 않았을 때 설치할 것 |
| `cube_project` | STM32 만. `.settings` 가 있는 폴더 |
| `files` | 받아 둘 파일 (SVD 등). 저장소에는 넣지 않는다 |
| `build` | 빌드 명령과 결과 파일 |

도구를 더하거나 버전을 올릴 때는 `devtools.json` 을 고친다. 스크립트는 그대로 둔다. zip 도구는 `url` 과 `sha256` 을 함께 바꾼다.

## 확인한 범위

- **Linux**: 빈 환경에서 툴체인, OpenOCD, ST 번들(GCC, CMake, Ninja), SVD 설치와 펌웨어 빌드.
- **Windows (Wine 으로 시험)**: 툴체인과 OpenOCD 설치, PATH 등록, 컴파일러 실행.
- **아직 확인하지 않음**: 실제 Windows PC 에서의 winget, VSCode 확장, ST 번들 설치. macOS. 보드 연결과 디버그.

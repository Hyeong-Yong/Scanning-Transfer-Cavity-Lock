# 적용 방법 — STCL v2 (실시간 UDP 스트리밍 + ScottPlot 모니터)

이 묶음은 `C:\Dev\STM32\STM32H7xx\Scanning Transfer Cavity Lock` 위에 덮어쓰도록
같은 폴더 구조로 만들어져 있습니다. 데스크톱 브리지가 끊겨 있어 자동 반영을 못 했으니
아래 순서로 적용해 주세요. (브리지가 돌아오면 제가 바로 반영할 수도 있습니다.)

## 1. Firmware — 12개 파일 덮어쓰기

```
Firmware/CM7/UDP_PROTOCOL.md                              (문서 v2로 교체)
Firmware/CM7/App/hw/hw_def.h
Firmware/CM7/App/hw/include/adc.h
Firmware/CM7/App/hw/include/etnet_udp.h
Firmware/CM7/App/hw/include/stcl/stcl.h
Firmware/CM7/App/hw/include/stcl/stcl_net.h
Firmware/CM7/App/hw/src/adc.c
Firmware/CM7/App/hw/src/etnet_udp.c
Firmware/CM7/App/hw/src/stcl/stcl.c
Firmware/CM7/App/hw/src/stcl/stcl_net.c
Firmware/CM7/App/hw/src/stcl/stcl_settings_storage.c
Firmware/CM7/App/hw/src/stcl/stcl_uart.c
```

`CMakeLists.txt`는 `file(GLOB ... CONFIGURE_DEPENDS)`로 소스를 수집하고 새 `.c`
파일은 추가되지 않았으므로 빌드 스크립트 수정은 필요 없습니다.

**주의 — Flash 설정 레코드가 버전 4로 올라갑니다.** 기존 보드의 v1~v3 레코드는
자동 마이그레이션됩니다(low threshold = high/2, `laser_kd` = 0, 파형 설정 기본값).
첫 부팅 후 `stcl config save`(또는 앱의 Save to flash)를 한 번 해 주면 v4로 다시
기록됩니다.

## 2. Software — 기존 양식 정리 후 새 프로젝트 반영

프로젝트 루트에 `_to_delete` 폴더를 만들고 아래 항목을 옮기세요. **Software 폴더
안에 두면 SDK가 `.cs`를 다시 컴파일하므로 반드시 Software 밖으로 빼야 합니다.**

```
Scanning Transfer Cavity Lock\_to_delete\  로 이동
  Software\Algorithm\        (PeakFinder, SignalFilter, SineFitter, ValueStabilizer)
  Software\Model\            (SvEthernetSubscriber, SvCaptureHub, SvFrameLayout, DataMessenger, XYdata)
  Software\Parameters\       (OvtCalibParameters, VoltageErrorParameters)
  Software\View\             (ucOvtView, ucOctView, ucOvtCalibView, CalibForm, ControllerForm, FitResultForm)
  Software\ViewModel\        (AnalysisManager, ChartManager, DataBufferManager, MultiChannel*, TrendChartManager)
  Software\Utility\          (기존 AppSettings.cs, CsvConverter.cs — 새 버전으로 대체됩니다)
  Software\obj\
  Software\MainForm.cs, MainForm.Designer.cs, MainForm.resx, MainForm.Win32.cs
  Software\Program.cs, App.config
  Software\OCTOVT_ETHERNET_IEC61850.csproj, .csproj.user, .slnx
  Software\README.md
```

유지: `.gitignore`, `.gitattributes`, `.vscode`, `AGENTS.md`.

그 다음 이 묶음의 `Software\` 전체를 복사해 넣으면 됩니다.

```
Software\ScanningTransferCavityLockMonitor.csproj     (AssemblyName = Scanning Transfer Cavity Lock Monitor)
Software\Scanning Transfer Cavity Lock Monitor.slnx
Software\App.config                                  (DeviceIp/DevicePort/WaveformBins/...)
Software\Program.cs, MainForm.cs, MainForm.Designer.cs
Software\Protocol\  (8개)   프레임 코덱, CRC-16/BUYPASS, STATUS/SCAN/ADC/DIAG/WAVEFORM 파서
Software\Device\    (2개)   UDP 클라이언트(단일 in-flight + 재전송), 디바이스 세션
Software\Utility\   (2개)   AppSettings(App.config), CsvLogger
Software\tools\     (2개)   stcl_sim.py(가상 보드), stcl_probe.py(프로토콜 검증 CLI)
```

NuGet 참조는 `ScottPlot.WinForms 5.1.58` 하나뿐입니다. SharpPcap · MathNet ·
ProEssentials · FontAwesome · IEC61850 관련 코드는 모두 제거됐습니다.

## 3. 보드 없이 먼저 확인하기

```powershell
# 가상 보드 실행 (100 Hz 스캔 + 파형 이벤트)
python Software\tools\stcl_sim.py

# 다른 창에서 프로토콜 검증
python Software\tools\stcl_probe.py 127.0.0.1 status
python Software\tools\stcl_probe.py 127.0.0.1 stream --seconds 3
```

앱의 App.config에서 `DeviceIp`를 `127.0.0.1`로 두고 실행하면 실제 보드 없이
전체 UI와 차트를 확인할 수 있습니다.

## 4. 펌웨어 알고리즘 호스트 테스트 (선택)

`tests/`의 하네스는 실제 `stcl.c`를 PC에서 컴파일해 6피크 탐색·서브샘플 피팅·
포인트 카운트·PI(D)·파형 엔벨로프를 검증합니다. Linux/WSL 또는 MSYS2에서:

```bash
cd Firmware/CM7/App
gcc -std=gnu11 -O1 -Wall -I. -Ihw -Ihw/include -Ihw/include/stcl \
    -Ihw/include/stcl/compensation -Icommon -Icommon/include -I../../../tests/stub \
    ../../../tests/harness.c  hw/src/stcl/stcl.c -o /tmp/t1 -lm && /tmp/t1
gcc ... ../../../tests/harness2.c hw/src/stcl/stcl.c -o /tmp/t2 -lm && /tmp/t2
```

## 5. 사용 순서 (실제 보드)

1. 앱에서 IP/포트 입력 → **Connect** (상태 폴링 시작, 현재 설정을 입력창에 채움)
2. **Start streaming** → 펌웨어가 100 Hz 스캔 이벤트 + 10 Hz 파형 엔벨로프 전송,
   차트에 파형·threshold 선·6개 피크 마커 표시. 같은 버튼을 다시 누르면 정지
   (STREAM_STOP, 펌웨어 전송 완전 중단)
3. 게인/설정 변경 → **Apply**, 필요하면 **Capture reference** → **Engage lock**
4. 설정 확정 후 **Save to flash** (락 해제 상태에서만 허용)

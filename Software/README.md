# Scanning Transfer Cavity Lock Monitor

STM32H747 보드의 락 상태를 보고 조작하는 PC 프로그램이다. 보드와는 UDP 로 통신하고
규격은 [`docs/STCL_UDP_PROTOCOL_V2.md`](../docs/STCL_UDP_PROTOCOL_V2.md) 에 있다.

![대시보드](docs/dashboard.png)

- .NET 10, C# 13
- [Avalonia](https://avaloniaui.net/) 12 (MVVM), CommunityToolkit.Mvvm, ScottPlot 5

## 빌드와 실행

.NET 10 SDK 가 필요하다. Visual Studio 에서는 `Scanning Transfer Cavity Lock Monitor.slnx`
를 열고 `StclMonitor.Desktop` 을 시작 프로젝트로 두고 F5 를 누른다. 명령줄에서는 이렇게 한다.

```
cd Software
dotnet run --project StclMonitor.Desktop -c Release
```

실행 파일은 `StclMonitor.Desktop/bin/Release/net10.0/` 에 생긴다.

## 써 보기

1. 왼쪽에서 **STM32H747 보드** 를 고르고 IP 주소와 포트를 확인한 뒤 **연결** 을 누른다.
   보드가 없으면 **시뮬레이터** 를 고른다. 프로그램 안에서 가짜 보드가 돈다.
2. **스트리밍 시작** 을 누르면 스캔 결과(100 Hz)와 파형이 들어온다.
3. **기준 잡기** 를 누르고, 끝나면 **락 켜기** 를 누른다. 기준이 없으면 버튼이 꺼져 있다.

보드는 DHCP 를 먼저 시도하고 약 10 초 안에 못 받으면 `192.168.50.200/24` 를 쓴다. 이때는
PC 도 `192.168.50.10/24` 처럼 같은 대역이어야 한다. 연결에 성공한 주소는 다음 실행 때 다시 나온다.

## 화면

| 페이지 | 하는 일 |
|---|---|
| 대시보드 | 락, 스캔 속도, 두 출력 상태, 빠른 실행 버튼, 스캔 파형 |
| 스캔 수집 | 스트리밍 설정, ADC 분해능, CSV 기록, 피크 여섯 개의 위치와 복사 |
| 락 제어 | 기준 잡기, 락, 이득, 기준값, 문턱, 피크 탐색 설정, 락 오차 그래프 |
| 보드 | 보드 정보와 진단, 플래시 저장, 기본값 복원, DAC 출력 경로 |

![락 제어](docs/lock.png)

설정 칸 오른쪽의 회색 값은 보드가 지금 쓰는 값이다. 테두리가 노란 칸은 아직 보내지 않은 값,
빨간 칸은 보낼 수 없는 값이다. 잘못된 값은 보드로 보내지 않는다. ADC 분해능, 기본값 복원,
DAC 출력 경로는 보드 동작이 잠깐 멈추므로 한 번 더 묻는다.

## 코드 구조

```
Software/
  StclMonitor.Desktop/   실행 파일. 시작 코드와 App.config 만 있다
  StclMonitor/
    Protocol/            프레임, CRC, 페이로드 해석
    Device/              UDP 통신(StclUdpClient), 보드 명령(StclDevice), 내장 시뮬레이터
    Services/            연결 상태, CSV 기록, 활동 기록, 확인 창
    ViewModels/Pages/    페이지마다 하나씩
    Views/               화면(axaml)과 그래프
    Controls/ Styles/    공용 컨트롤과 색, 글꼴
    Bootstrap/ MainApp/  의존성 등록, 페이지 생성
  tools/                 Python 시뮬레이터와 명령줄 클라이언트
```

의존 방향은 `Views → ViewModels → Services → Device → Protocol` 이다. 페이지를 더할 때는
`ViewModels/Pages` 와 `Views/Pages` 에 짝이 되는 파일을 만들고 `Bootstrapper` 에 등록한다.
클래스별 자세한 내용은 [`docs/STCL_CSHARP_API.md`](../docs/STCL_CSHARP_API.md) 에 있다.

## Python 도구

통신까지 따로 시험할 때 쓴다. 표준 라이브러리만 쓴다.

```
python3 tools/stcl_sim.py --port 5111 --drop-rate 0.02
python3 tools/stcl_probe.py 192.168.50.200 status
python3 tools/stcl_probe.py 127.0.0.1 stream --port 5111 --seconds 2
```

`stcl_sim.py` 는 `127.0.0.1` 로 연결한다. `--drop-rate` 는 패킷을 일부러 버리는 비율이다.

## App.config

실행 파일 옆의 `Scanning Transfer Cavity Lock Monitor.dll.config` 를 읽고 쓴다.

| 키 | 기본값 | 뜻 |
|---|---|---|
| `DeviceIp` | `192.168.50.200` | 보드 주소. 연결에 성공하면 바뀐다 |
| `DevicePort` | `5100` | 보드의 UDP 포트. 연결에 성공하면 바뀐다 |
| `WaveformBins` | `1024` | 파형 구간 수, 64 ~ 1024. 보드가 8 의 배수로 내린다 |
| `WaveformIntervalScans` | `10` | 몇 스캔마다 파형을 보낼지, 1 ~ 1000 |
| `CsvDirectory` | (비어 있음) | CSV 폴더. 비우면 실행 파일 옆의 `csv` |

## CSV

**CSV 기록** 을 켜면 `stcl_<yyyyMMdd_HHmmss>.csv` 에 스캔마다 한 줄을 쓴다. 시각, 스캔 번호, 락,
피크 여섯 개의 위치(틱과 µs), R, 오차, 적분값, 두 출력, 그때의 문턱과 기준값이 들어간다. 1 초마다
디스크에 쓰므로 기록 중에도 열어 볼 수 있고, 쓰기에 실패하면 기록을 멈추고 화면에 알린다.

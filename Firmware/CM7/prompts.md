# [Prompt for Claude Code] STM32H747 기반 고정밀 STCL(Scanning Transfer Cavity Lock) 펌웨어 구현 사양서

## 1. 프로젝트 개요 (Project Overview)
본 프로젝트는 **STM32H747 (Cortex-M7 코어 단독 구동)** MCU를 사용하여 파브리-페로 공진기(Fabry-Pérot Cavity) 기반의 **STCL (Scanning Transfer Cavity Lock)** 시스템을 구현하는 것입니다.
기준 레이저(Reference / Master Laser)와 대상 레이저(Target / Slave Laser)의 투과 피크를 8.333333 MSPS Dual Interleaved ADC로 수집하고, 선형화된 역수 로렌츠 피팅(Linearized Lorentzian Fitting)을 통해 서브-샘플 타임스탬프를 연산한 후 외장 SPI DAC를 통해 PZT 및 Slave Laser 전류를 실시간 100 Hz PI 피드백 제어합니다.

---

## 2. 하드웨어 구성 및 핀 매핑 (Hardware Architecture & Pinouts)

### [MCU & Clock]
- **MCU**: STM32H747XI (Cortex-M7 @ 400 MHz)
- **메모리 배치**: DMA 수집 버퍼는 32-byte 정렬된 전용 `.dma_buffer` section에 배치하고, CPU가 읽기 전에 D-Cache를 invalidate합니다.

### [하드웨어 블록 & 인터페이스]
1. **TIM2 (Trigger In & ADC Sample Master)**
   - **Slave Mode**: `Reset Mode` (외부 TTL 수신 시 카운터 하드웨어 자동 `CNT = 0` 리셋)
   - **Trigger Source**: `ETR1` (외부 스캔 드라이버 SA201의 TRIGGER OUT 신호 입력)
   - **TRGO**: `Update Event` (ADC1 하드웨어 변환 트리거)
   - **PA15**: Trigger In

2. **Dual Interleaved ADC (ADC1 + ADC2)**
   - **Mode**: `Dual regular interleaved mode only`
   - **Resolution**: 12-bit
   - **Master/Slave**: ADC1 (Master, TIM2 TRGO로 트리거), ADC2 (Slave)
   - **DMA**: ADC1에 연결된 `DMA1 Stream 1`, Mode는 **`Circular Mode`** (하드웨어 자동 무한 순환 수집)
   - **Data Width**: Peripheral = `Word (32-bit)`, Memory = `Word (32-bit)` (ADC1 16bit + ADC2 16bit가 인터리브 패킹 수집)
   - **PA0_C(ADC12)**

3. **EXTI (물리 제어 입력)**
   - **PC4 (`EXTI4`)**: Lock ON/OFF 물리 스위치 입력 (아두이노 `bump` 변수 역할, Falling 또는 Rising Edge 감지)

4. **SPI1 (외장 고정밀 DAC)**
   - **PC7**: Chip Select (`GPIO_Output`)
   - **PD3**: SPI2_SCK, **PC3_C**: SPI2_MOSI (Baud Rate 50 MHz)
   - **DAC 분해능**: 16-bit 외장 SPI DAC (Channel 1: Cavity PZT, Channel 2: Slave Laser Current)

5. **내부 DAC**
   - **PA4**: OUTPUT 1 (Cavity PZT)
   - **PA5**: OUTPUT 2 (Slave Laser Current)

---

## 3. 핵심 알고리즘 요구사항 (Software Requirements)

### 3.1. 스캔 데이터 규격
- **스캔 주율**: 100 Hz (1 주기 = 10 ms = 10,000 us)
- **샘플링**: ADC1 trigger/pair rate 4.166667 MHz (240 ns), ADC1+ADC2 통합 8.333333 MSPS (버퍼 sample 간격 120 ns)
- **버퍼 크기**: `83,334` samples (`uint16_t adc_buf_x[83334]`), 10.00008 ms. DMA double-buffer의 각 target은 41,667개의 32-bit CDR word를 수신합니다.

### 3.2. 피크 탐색 및 고속화 (Fast Peak Search)
- 스캔 1주기(10ms) 내에 **Up-scan 피크 3개($M_1, S, M_2$) + Down-scan 피크 3개($M_2, S, M_1$) = 총 6개 피크**를 탐색.
- **최적화 기법**:
  1. 기본 8점 stride와 후보 주변 기본 ±833-sample ROI를 적용하여 83,334개 전수 탐색 병목 차단. stride/ROI/fit 폭은 UART CLI로 설정하며 Flash에 저장합니다.
  2. 노이즈 바닥 전압 문턱값(Threshold, 예: 500 LSB) 이하 데이터는 고속 스킵.

### 3.3. 서브-샘플 피크 정점 산출: 역수 선형 로렌츠 피팅 (Linearized Lorentzian Fitting)
- 파브리-페로 피크의 물리적 로렌츠 파형 $y(x) = \frac{A}{1 + ((x-x_0)/\gamma)^2}$ 반영.
- 기본값은 신호 $y$의 상위 9개 점($k = -4 \sim +4$)에 대해 역수 변환 $z_k = \frac{1}{y_k}$ 적용 후 2차 다항식 $z = c_0 + c_1 k + c_2 k^2$의 최소자승 계수를 산출합니다. 런타임 fit half-width가 바뀌면 코드가 $N$, $\sum k^2$, $\sum k^4$를 일반식으로 다시 계산합니다. 기본 9점일 때:
  - $c_1 = \frac{\sum k \cdot z_k}{60}$
  - $c_2 = \frac{9 \sum (k^2 \cdot z_k) - 60 \sum z_k}{2772}$
  - 서브샘플 오프셋: $\delta = -\frac{c_1}{2 c_2}$
  - 정밀 피크 위치: $t_{\text{peak}} = \text{max\_i} + \delta$

### 3.4. 비선형성/열 드리프트 보상 및 PI 피드백 제어
- **Up-scan 비율**: $R_{\text{up}} = \frac{S_{\text{up}} - M1_{\text{up}}}{M2_{\text{up}} - M1_{\text{up}}}$
- **Down-scan 비율**: $R_{\text{dn}} = \frac{M1_{\text{dn}} - S_{\text{dn}}}{M1_{\text{dn}} - M2_{\text{dn}}}$ (역방향 스캔을 Up과 같은 M1→M2 좌표로 변환)
- **대칭 삼각파 평균**: $R_{\text{final}} = \frac{R_{\text{up}} + R_{\text{dn}}}{2.0}$
- **Cavity 위치**: $t_{M1}=\frac{t_{M1,up}+(N-t_{M1,dn})}{2}$로 down index를 mirror한 뒤 평균합니다.
- **Reference 초기화**: UART CLI의 `stcl ref capture`가 완전한 up/down 스캔 10회를 평균해 cavity/laser reference로 설정하고 CRC32 Flash 레코드에 저장합니다.
- **PI 제어 (Cavity & Slave Laser)**:
  - `g_bump_lock_enable == 1`일 때만 PI 연산 및 SPI DAC 출력.
  - `g_bump_lock_enable == 0`일 때는 적분항(`error_integral = 0.0f`) 리셋 및 기본 오프셋 전압 출력.
  - Anti-windup 클램핑 적용 (적분항 $\pm 5000$ 제한).

---

## 4. 코드 생성 요구사항 (Implementation Prompt)
기존 파일은 양식입니다.
1.  CM7 폴더에 삭제하고자하는 기능이 있습니다. ovtoct.c, ovtoct_uart.c, ethernet_udp.c, ethernet.c, pwm.c, galvano.c, galvano_uart.c, Modules 폴더의 libiec61850 및 SV 관련 파일 삭제 및 활용 코드도 없애줘.
2. adc.c를 위 구조에 맡게 다시 작성해주고, 알고리즘은 CM7/hw/src에 stcl 폴더를 만들어주고 stcl.c를 만들어서 여기에 알고리즘을 만들어줘.
3. ovtoct.c, ovtoct_uart.c를 아키택쳐를 참고하면 PC와 통신하여 데이터를 주고 받는 프로토콜이 있습니다. PC에서 명령어를 전달 및 데이터를 주고 받을수 있도록 stcl.c, stcl_uart.c를 만들도록 고려해줘야 됩니다.
4. dac8562.c(외부 SPI 용 DAC)를 참고하고 내부 dac.c를 참고하여 uart에 입력 시에 dac 모드가 선택되도록 해줘요.
5. 아두이노 예제 코드 및 관련 논문을 첨부합니다. 100% 똑같지는 않지만, 이를 참고하면 더 효율적으로 작업할수 있겠죠? 경로 example 폴더에 예제 코드와 관련 논문이 있습니다. 참고하세요.


최종적으로 완전하고 빌드 가능한 C 코드를 작성해라.

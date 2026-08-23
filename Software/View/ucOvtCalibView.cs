using MathNet.Numerics;
using OCTOVT_ETHERNET_IEC61850.Model;
using OCTOVT_ETHERNET_IEC61850.Parameters;
using OCTOVT_ETHERNET_IEC61850.ViewModel;
using System.ComponentModel;
using System.Diagnostics;

namespace OCTOVT_ETHERNET_IEC61850
{
    public partial class ucOvtCalibView : UserControl
    {
        // 실시간으로 계속 받아올 진폭 값 (백그라운드 스레드에서 갱신됨)
        private double _liveMeasuredAmp;

        private readonly BindingList<CalPoint> _table = new BindingList<CalPoint>();
        private readonly ChartManager _chartManager;

        private bool _subscribed;

        // 아직 [적용]하지 않은 계산 결과. 적용된 계수와 구분해서 보여 준다.
        private double _previewSlope;
        private double _previewIntercept;
        private bool _hasPreview;

        public ucOvtCalibView()
        {
            InitializeComponent();

            _chartManager = new ChartManager(OvtCalPlot);
            _chartManager.InitializeCalibrationChart();

            ConfigureGrid();

            // 전압을 치고 Enter 로 바로 추가할 수 있게 한다.
            // 포인트를 여러 개 찍는 작업이라 매번 마우스로 버튼까지 가는 게 번거롭다.
            txtAppliedVoltage.KeyDown += (s3, e3) =>
            {
                if (e3.KeyCode != Keys.Enter) return;
                e3.SuppressKeyPress = true;   // 처리했음을 알려 경고음을 막는다
                btnAddPoint_Click(btnAddPoint, EventArgs.Empty);
            };

            // VisibleChanged 는 Designer 에서 이미 연결되어 있다. 여기서 또 붙이면 두 번 호출된다.

            // 그리드에서 셀을 직접 고치면 _table 만 바뀌고 그래프/수식이 옛 값에 머문다.
            _table.ListChanged += (s2, e2) => UpdateGraph();

            // 보이는 상태로 Dispose 되면 static 이벤트에 구독이 남아 컨트롤이 수거되지 않는다.
            this.Disposed += (s, e) => Unsubscribe();

            lblLiveAmp.Text = "-- [mV]";
            UpdateResultLabel();
        }

        /// <summary>
        /// 열을 자동 생성에 맡기지 않고 직접 정의한다.
        /// 자동 생성이면 헤더가 속성 이름(AppliedVoltage / MeasuredAmp)으로 나와 단위를 알 수 없다.
        /// 여기서 단위를 못 박아 두지 않으면, 화면의 실시간 값이 mV 라서
        /// 표의 V 값도 mV 로 오해하고 1000배 틀린 계수를 만들게 된다.
        /// </summary>
        private void ConfigureGrid()
        {
            dgvLookupTable.AutoGenerateColumns = false;
            dgvLookupTable.Columns.Clear();

            dgvLookupTable.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colAppliedVoltage",
                DataPropertyName = nameof(CalPoint.AppliedVoltage),
                HeaderText = "Applied Voltage [kV]",
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Format = "F3",
                    Alignment = DataGridViewContentAlignment.MiddleRight
                }
            });

            dgvLookupTable.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colMeasuredAmp",
                DataPropertyName = nameof(CalPoint.MeasuredAmp),
                HeaderText = "Measured Amp [V]",
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Format = "G6",
                    Alignment = DataGridViewContentAlignment.MiddleRight
                }
            });

            dgvLookupTable.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            dgvLookupTable.DataSource = _table;
        }

        /// <summary>
        /// 수식 라벨은 '지금 실제로 환산에 쓰이는 계수'와 '아직 적용하지 않은 계산값'을 구분해서 보여 준다.
        /// 예전에는 둘을 같은 자리에 같은 모양으로 찍어서, 화면에 보이는 식과 실제 적용된 식이
        /// 다른데도 사용자가 알 방법이 없었다.
        /// </summary>
        private void UpdateResultLabel()
        {
            var c = OvtCalibParameters.Current;

            // 한 줄로 이어 붙이면 라벨 폭을 넘겨 뒷부분이 잘린다(예전에 수식이 "+ b" 에서 끊겼다).
            // 라벨을 고정 폭 여러 줄로 두고 줄바꿈으로 나눈다.
            string applied = c.IsCalibrated
                ? $"적용됨:  V[kV] = {c.Slope:F6} × A[V] + {c.Intercept:F6}" +
                  (OvtCalibParameters.RestoredFromConfig ? "   (restored)" : string.Empty)
                : "적용됨:  없음      (V[kV] = a × A[V] + b)";

            string points = $"교정 포인트 {_table.Count} 개";

            bool previewDiffers = _hasPreview &&
                (!c.IsCalibrated || Math.Abs(_previewSlope - c.Slope) > 1e-12
                                 || Math.Abs(_previewIntercept - c.Intercept) > 1e-12);

            if (!previewDiffers)
            {
                lblResult.Text = applied + Environment.NewLine + points;
                lblResult.ForeColor = SystemColors.ControlText;
                return;
            }

            lblResult.Text = applied + Environment.NewLine +
                             $"미적용 계산값:  V[kV] = {_previewSlope:F6} × A[V] + {_previewIntercept:F6}" +
                             Environment.NewLine + points;
            lblResult.ForeColor = System.Drawing.Color.DarkOrange;
        }

        // ================= 실시간 진폭 수신 =================
        private void ReceiveAmplitude(double amp)
        {
            _liveMeasuredAmp = amp;

            try
            {
                if (IsDisposed || !IsHandleCreated) return;

                Action update = () => lblLiveAmp.Text = $"{(amp * 1000):F4} [mV]";
                if (InvokeRequired) BeginInvoke(update);
                else update();
            }
            catch (ObjectDisposedException) { /* 종료 중 */ }
            catch (InvalidOperationException ex) { Debug.WriteLine($"[Calib] {ex.Message}"); }
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            DataMessenger.OnAmplitudeUpdated += ReceiveAmplitude;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            DataMessenger.OnAmplitudeUpdated -= ReceiveAmplitude;
            _subscribed = false;
        }

        private void ucOvtCalibView_VisibleChanged(object? sender, EventArgs e)
        {
            if (this.Visible) Subscribe();
            else Unsubscribe();
        }

        // ================= 버튼 이벤트 =================
        private void btnAddPoint_Click(object? sender, EventArgs e)
        {
            if (!double.TryParse(txtAppliedVoltage.Text, out double refV) || !double.IsFinite(refV))
            {
                MessageBox.Show("인가 전압을 숫자로 입력해주세요.", "입력 오류", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            double amp = _liveMeasuredAmp;
            if (!double.IsFinite(amp))
            {
                MessageBox.Show("측정 진폭이 아직 유효하지 않습니다.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _table.Add(new CalPoint { AppliedVoltage = refV, MeasuredAmp = amp });
            UpdateGraph();
        }

        private void btnCalculate_Click(object? sender, EventArgs e)
        {
            // 미리보기 전용이다. 예전에는 여기서 전역 계수를 바꿔 버려서
            // "계산만 눌러 봤는데" 실시간 환산식이 조용히 바뀌고, 저장은 안 되어
            // 다음 실행에 슬그머니 옛 값으로 돌아갔다.
            if (!TryFit(out double slope, out double intercept)) return;

            _previewSlope = slope;
            _previewIntercept = intercept;
            _hasPreview = true;

            UpdateResultLabel();
        }

        private void btnApply_Click(object? sender, EventArgs e)
        {
            if (!TryFit(out double slope, out double intercept)) return;

            _hasPreview = false;
            string equation = $"V = {slope:F6} * Amp + {intercept:F6}";

            if (OvtCalibParameters.TryApplyAndSave(slope, intercept, out string error))
            {
                UpdateResultLabel();
                MessageBox.Show($"교정이 완료되었습니다!\n{equation}\n\n설정 파일에 저장되어 다음 실행 때 복원됩니다.",
                    "교정 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                // 계수는 이번 실행에는 적용됐지만 저장은 실패한 상태다. 그냥 넘어가면 안 된다.
                UpdateResultLabel();
                MessageBox.Show(
                    $"교정은 적용됐지만 설정 파일 저장에 실패했습니다.\n{equation}\n\n{error}\n\n" +
                    "프로그램을 다시 켜면 교정이 풀립니다.",
                    "저장 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnClearTable_Click(object? sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                "수집된 교정 포인트와 함께,\n" +
                "적용/저장된 교정 계수(Slope·Intercept)까지 모두 삭제됩니다.\n\n" +
                "계속하시겠습니까?",
                "교정 전체 초기화",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (result != DialogResult.Yes) return;

            _table.Clear();

            // 저장된 계수까지 같이 지운다. 화면만 비우고 파일에 남겨 두면
            // 다음 실행 때 지웠다고 생각한 교정이 되살아난다.
            bool saved = OvtCalibParameters.TryResetAndSave(out string error);

            _hasPreview = false;
            UpdateGraph();

            if (saved)
            {
                MessageBox.Show("데이터와 저장된 교정 계수가 모두 초기화되었습니다.",
                    "알림", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show($"화면은 초기화됐지만 설정 파일 갱신에 실패했습니다.\n{error}\n\n" +
                    "다음 실행 때 이전 교정 계수가 복원될 수 있습니다.",
                    "저장 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void btnDeleteSelected_Click(object? sender, EventArgs e)
        {
            var currentRow = dgvLookupTable.CurrentRow;
            if (currentRow == null || currentRow.IsNewRow) return;

            int rowIndex = currentRow.Index;
            if (rowIndex < 0 || rowIndex >= _table.Count) return;

            _table.RemoveAt(rowIndex);
            UpdateGraph();
        }

        // ================= 피팅 / 그래프 =================
        public class CalPoint
        {
            // BindingList 에 바인딩되는 항목은 클래스여야 한다.
            // struct 로 두면 DataGridView 에서 셀을 편집해도 박싱된 사본만 바뀌어 리스트에 반영되지 않는다.
            public double AppliedVoltage { get; set; }
            public double MeasuredAmp { get; set; }
        }

        private bool TryFit(out double slope, out double intercept)
        {
            slope = 0;
            intercept = 0;

            if (_table.Count < 2)
            {
                MessageBox.Show("최소 2개 이상의 교정 데이터가 필요합니다.", "알림", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            var fit = PerformLinearFitting(_table);
            if (fit == null)
            {
                MessageBox.Show("측정 진폭이 모두 동일해 기울기를 계산할 수 없습니다.\n서로 다른 전압에서 다시 측정해 주세요.",
                    "피팅 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            slope = fit.Value.slope;
            intercept = fit.Value.intercept;
            return true;
        }

        /// <summary>y = a·x + b 선형 회귀. 계산이 불가능하면 null.</summary>
        private static (double slope, double intercept)? PerformLinearFitting(IEnumerable<CalPoint> points)
        {
            double[] xData = points.Select(p => p.MeasuredAmp).ToArray();
            double[] yData = points.Select(p => p.AppliedVoltage).ToArray();

            if (xData.Length < 2) return null;

            // x 가 전부 같으면 기울기가 정의되지 않아 NaN/Infinity 가 나온다.
            double xMin = xData.Min();
            double xMax = xData.Max();
            if (xMax - xMin == 0) return null;

            try
            {
                var line = Fit.Line(xData, yData); // Item1: 절편, Item2: 기울기
                if (!double.IsFinite(line.Item1) || !double.IsFinite(line.Item2)) return null;
                return (slope: line.Item2, intercept: line.Item1);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Calib] Fit.Line: {ex.Message}");
                return null;
            }
        }

        private void UpdateGraph()
        {
            if (_table.Count == 0)
            {
                _hasPreview = false;
                UpdateResultLabel();
                _chartManager.UpdateCalibrationChart(Array.Empty<double>(), Array.Empty<double>(), 0, 0);
                return;
            }

            double[] xData = _table.Select(p => p.MeasuredAmp).ToArray();
            double[] yData = _table.Select(p => p.AppliedVoltage).ToArray();

            double slope = 0;
            double intercept = 0;

            if (_table.Count >= 2)
            {
                var fit = PerformLinearFitting(_table);
                if (fit.HasValue)
                {
                    slope = fit.Value.slope;
                    intercept = fit.Value.intercept;
                    _previewSlope = slope;
                    _previewIntercept = intercept;
                    _hasPreview = true;
                }
                else
                {
                    _hasPreview = false;
                }
            }

            UpdateResultLabel();
            _chartManager.UpdateCalibrationChart(xData, yData, slope, intercept);
        }
    }
}

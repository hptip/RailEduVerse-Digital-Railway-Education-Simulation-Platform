using System;
using System.Globalization;
using System.Linq;

internal sealed class BimV3ScenarioRun
{
    public BimV3ScenarioRun() { }
    public string Code { get; set; }
    public string Workspace { get; set; }
    public string Namespace { get; set; }
    public string AssetId { get; set; }
    public int Step { get; set; }
}

internal sealed class BimV3Guided
{
    internal sealed class Scenario
    {
        public readonly string Code, Name, Role, Section, Type, Namespace;
        public readonly (string Signal, string Instructions)[] Steps;

        public Scenario(string code, string name, string role, string section, string type, params (string, string)[] steps)
        {
            Code = code; Name = name; Role = role; Section = section; Type = type;
            Namespace = section is "rail" or "bridge" ? section : "infrastructure";
            Steps = steps;
        }
    }

    static readonly (string, string) Select = ("select", "Chọn đúng cấu kiện theo mã được chỉ định.");
    static readonly (string, string) Focus = ("focus", "Nhấn Định vị để đưa camera tới cấu kiện.");
    static readonly (string, string) Technical = ("technical", "Mở tab Thông số và đối chiếu nguồn dữ liệu.");
    static readonly (string, string) Inspect = ("Inspection:Confirmed", "Lưu bản nháp kiểm tra rồi xác nhận.");
    static readonly (string, string) Defect = ("Defect:Open", "Ghi khiếm khuyết từ phiếu kiểm tra.");
    static readonly (string, string) Job = ("WorkOrder:Planned", "Tạo công việc dự kiến cho cấu kiện.");
    static readonly (string, string) Section = ("Section", "Bật Mặt cắt và quan sát bộ phận bên trong.");

    internal static readonly Scenario[] All =
    {
        new("KB01", "Kiểm tra định kỳ cầu SO 201", "Kiểm tra kết cấu", "bridge", "BridgeSpan",
            Select, Focus, Technical, Inspect),
        new("KB02", "Kiểm tra gối cầu", "Kỹ thuật cầu", "bridge", "BridgeBearing", Select,
            ("Isolation|Xray", "Bật Cô lập hoặc X-ray. Đối chiếu gối với cụm đỡ."), Technical, Inspect),
        new("KB03", "Thay bộ liên kết ray", "Bảo trì ray", "rail", "Fastener", Select, Inspect, Defect, Job,
            ("Replacement:Confirmed", "Lập và xác nhận hồ sơ thay thế liên kết với công việc.")),
        new("KB04", "Kiểm tra thấm nước vỏ hầm", "Kiểm tra hầm", "forest01", "TunnelLining", Select, Section, Inspect, Job),
        new("KB05", "Kiểm tra dây tiếp xúc", "Điện tiếp xúc", "open", "ContactWire", Select, Technical,
            ("inspection.measurements", "Xác nhận kiểm tra có ít nhất một phép đo và ngày hẹn tiếp theo.")),
        new("KB06", "Bảo trì cách điện", "Điện tiếp xúc", "open", "Insulator", Select, Focus, Job,
            ("Maintenance:Confirmed", "Lưu và xác nhận kết quả bảo trì.")),
        new("KB07", "Theo dõi lớp nền đường", "Quan trắc nền", "formation", "FormationLayer", Select, Section,
            ("inspection.measurements", "Xác nhận lần kiểm tra đầu có đo và ngày hẹn."),
            ("inspection.second", "Tạo phiếu thứ hai có đo và ngày hẹn để so sánh."), ("history", "Mở lịch sử phiên bản của phiếu.")),
        new("KB08", "Kiểm tra thoát nước", "Bảo trì thoát nước", "formation", "Drainage", Select, Inspect, Defect, Job,
            ("inspection.second", "Xác nhận phiếu kiểm tra lại có phép đo và ngày hẹn.")),
        new("KB09", "Đối chiếu hồ sơ Excel", "Quản lý hồ sơ", "rail", "Rail", Select,
            ("export", "Xuất Excel trong màn hình nghiệp vụ cấu kiện. Sửa tiêu đề hoặc ghi nhận của phiếu nháp."),
            ("preview", "Nhập bản nháp, xem trước thay đổi."), ("import", "Xác nhận nhập phiên bản đã xem trước."),
            ("history", "Bấm bản ghi lịch sử để xem nội dung thay đổi.")),
        new("KB10", "Lập kế hoạch bảo trì tổng thể", "Điều phối bảo trì", "formation", "SlopeProtection",
            ("overview", "Mở Tổng quan BIM."), ("due", "Chọn KPI công việc quá hạn."),
            Focus, ("export", "Mở nghiệp vụ của cấu kiện và xuất báo cáo Excel."))
    };

    readonly BimV3Operations store;
    internal Scenario Current { get; private set; }
    internal BimV3ScenarioRun Run { get; private set; }
    internal bool Complete => Current != null && Run.Step >= Current.Steps.Length;
    internal string Workspace => Run?.Workspace ?? BimV3Operations.Official;
    internal BimV3Guided(BimV3Operations store) { this.store = store; }

    internal void Start(Scenario scenario, bool restart)
    {
        var run = restart ? null : store.ReadScenario(scenario.Code);
        if (run == null)
        {
            var asset = store.FindTrainingAsset(scenario.Section, scenario.Type);
            if (string.IsNullOrEmpty(asset)) throw new InvalidOperationException("Chưa có cấu kiện đào tạo phù hợp cho " + scenario.Code + ".");
            run = new BimV3ScenarioRun { Code = scenario.Code, Workspace = BimV3Operations.TrainingWorkspace(),
                Namespace = scenario.Namespace, AssetId = asset };
            var key = new BimV3AssetKey(run.Namespace, run.AssetId);
            if (scenario.Code == "KB09") store.Save(run.Workspace, key, "Operation", BimV3OperationKind.Inspection,
                new BimV3OperationData { Title = "Phiếu nháp đối chiếu Excel", Date = BimV3WorkbenchPanel.Today(),
                    Notes = "Dữ liệu thực hành. Chỉnh sửa tiêu đề hoặc ghi nhận." });
            if (scenario.Code == "KB10") store.Save(run.Workspace, key, "Maintenance", BimV3OperationKind.WorkOrder,
                new BimV3OperationData { Title = "Rà soát mái gia cố", Date = Past(14), Due = Past(2), Priority = "Theo dõi",
                    Notes = "Mốc hạn dành cho thực hành điều phối." });
            store.SaveScenario(run);
        }
        Current = scenario;
        Run = run;
    }

    static string Past(int days) => DateTime.Today.AddDays(-days).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal void Exit() { Current = null; Run = null; }

    internal bool Signal(string signal, string asset)
    {
        if (Run == null || Complete || asset != Run.AssetId && signal is not ("overview" or "due")) return false;
        if (!Current.Steps[Run.Step].Signal.Split('|').Contains(signal, StringComparer.Ordinal)) return false;
        Run.Step++;
        try { store.SaveScenario(Run); } catch { Run.Step--; throw; }
        return true;
    }

    internal bool Committed(BimV3Operation operation)
    {
        if (Run == null || operation.Workspace != Run.Workspace || operation.AssetId != Run.AssetId ||
            operation.Namespace != Run.Namespace || Complete) return false;
        var required = Current.Steps[Run.Step].Signal;
        if (required is "inspection.measurements" or "inspection.second" &&
            operation.Kind == nameof(BimV3OperationKind.Inspection) && operation.State == "Confirmed")
        {
            var value = operation.Read();
            if ((value.Measurements?.Length ?? 0) == 0 || string.IsNullOrWhiteSpace(value.Due)) return false;
            if (required == "inspection.second" && store.Page(Run.Workspace, operation.Asset,
                    kind: BimV3OperationKind.Inspection, limit: 100).Count(item => item.State == "Confirmed") < 2) return false;
            return Signal(required, operation.AssetId);
        }
        return Signal(operation.Kind + ":" + operation.State, operation.AssetId);
    }
}

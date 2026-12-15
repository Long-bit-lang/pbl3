using System.Text.Json;
using System.Text.Json.Nodes;
using HoSoMat.AI;
using HoSoMat.AI.Llm;
using HoSoMat.AI.Tools;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;

namespace HoSoMat.Tests.TangAI.HoTro;

/// <summary>Mô hình giả: trả lần lượt các phản hồi trong kịch bản và ghi lại mọi yêu cầu.</summary>
internal sealed class LlmClientGia : ILlmClient
{
    private readonly Queue<Func<Action<string>?, CancellationToken, Task<LlmResponse>>> _kichBan = new();

    public List<LlmRequest> DaNhan { get; } = new();

    public string NhaCungCap => NhaCungCapAI.Ollama;

    public LlmClientGia Buoc(Func<Action<string>?, CancellationToken, Task<LlmResponse>> buoc)
    {
        _kichBan.Enqueue(buoc);
        return this;
    }

    public LlmClientGia TraVe(LlmResponse phanHoi) => Buoc((_, _) => Task.FromResult(phanHoi));

    public LlmClientGia TraLoi(string noiDung, int? vao = null, int? ra = null, LyDoDung lyDo = LyDoDung.KetThuc) =>
        TraVe(new LlmResponse { NoiDung = noiDung, TokenVao = vao, TokenRa = ra, LyDoDung = lyDo });

    public LlmClientGia GoiCongCu(params LlmToolCall[] loiGoi) =>
        TraVe(new LlmResponse { ToolCalls = loiGoi, LyDoDung = LyDoDung.GoiTool });

    public LlmClientGia Nem(Exception loi) => Buoc((_, _) => Task.FromException<LlmResponse>(loi));

    /// <summary>Mô hình "treo": chỉ kết thúc khi bị hủy.</summary>
    public LlmClientGia Treo() => Buoc(async (_, ct) =>
    {
        await Task.Delay(Timeout.Infinite, ct);
        return new LlmResponse();
    });

    public Task<LlmResponse> GuiAsync(LlmRequest yeuCau, Action<string>? khiCoChu = null, CancellationToken ct = default)
    {
        DaNhan.Add(yeuCau);
        if (_kichBan.Count == 0)
            throw new InvalidOperationException("Kịch bản của mô hình giả đã hết.");
        return _kichBan.Dequeue()(khiCoChu, ct);
    }

    public Task<KetQuaKetNoiAIDTO> KiemTraKetNoiAsync(string model, CancellationToken ct = default) =>
        Task.FromResult(new KetQuaKetNoiAIDTO { ThanhCong = true });
}

internal sealed class FactoryGia : ILlmClientFactory
{
    private readonly ILlmClient _client;

    public FactoryGia(ILlmClient client) => _client = client;

    public List<string> DaYeuCau { get; } = new();

    public ILlmClient Tao(string nhaCungCap)
    {
        DaYeuCau.Add(nhaCungCap);
        return _client;
    }
}

/// <summary>Nhật ký agent + cấu hình AI giả, lưu trong bộ nhớ.</summary>
internal sealed class NhatKyGia : INhatKyAgentService
{
    public List<GhiNhatKyDTO> Dong { get; } = new();
    public List<string> LoaiDaHoi { get; } = new();
    public CauHinhAIDTO? CauHinh { get; set; } = new() { ThoiGianChoGiay = 30 };
    public bool NemKhiGhi { get; set; }

    public Task<CauHinhAIDTO> LayCauHinhAsync(string loaiAgent, CancellationToken ct = default)
    {
        LoaiDaHoi.Add(loaiAgent);
        return Task.FromResult(CauHinh!);
    }

    public Task GhiAsync(GhiNhatKyDTO log, CancellationToken ct = default)
    {
        if (NemKhiGhi) throw new InvalidOperationException("Không ghi được CSDL.");
        ct.ThrowIfCancellationRequested(); // ghi nhật ký không được phụ thuộc token đã hủy
        Dong.Add(log);
        return Task.CompletedTask;
    }

    public Task<bool> ConLuotAsync(int maTaiKhoan, string loaiAgent, CancellationToken ct = default) => Task.FromResult(true);

    /// <summary>Các dòng ghi lượt gọi mô hình (TenTool = null).</summary>
    public List<GhiNhatKyDTO> LuotMoHinh => Dong.Where(d => d.TenTool is null).ToList();
    public List<GhiNhatKyDTO> LuotCongCu => Dong.Where(d => d.TenTool is not null).ToList();
}

internal sealed class CongCuGia : ITool
{
    private readonly Func<JsonElement, CancellationToken, Task<string>> _xuLy;

    public CongCuGia(string ten, Func<JsonElement, CancellationToken, Task<string>>? xuLy = null)
    {
        Ten = ten;
        _xuLy = xuLy ?? ((_, _) => Task.FromResult("{\"ok\":true}"));
    }

    public string Ten { get; }
    public string MoTa => "Công cụ giả";
    public JsonObject InputSchema => new() { ["type"] = "object" };
    public List<string> DauVaoDaNhan { get; } = new();

    public Task<string> ThucThiAsync(JsonElement input, CancellationToken ct = default)
    {
        DauVaoDaNhan.Add(input.GetRawText());
        return _xuLy(input, ct);
    }
}

/// <summary>IProgress đồng bộ (Progress&lt;T&gt; chạy bất đồng bộ nên không dùng được trong kiểm thử).</summary>
internal sealed class TienTrinhGhiLai : IProgress<string>
{
    public List<string> DaNhan { get; } = new();
    public void Report(string value) => DaNhan.Add(value);
}

internal static class Tien
{
    public static JsonElement Js(string json)
    {
        using var taiLieu = JsonDocument.Parse(json);
        return taiLieu.RootElement.Clone();
    }

    public static JsonObject Obj(string json) => JsonNode.Parse(json)!.AsObject();

    public static LlmToolCall Goi(string ten, string thamSo = "{}", string id = "call_0") =>
        new() { Id = id, Ten = ten, DauVao = Js(thamSo) };

    public static AgentRequest YeuCau(string cauHoi = "Ông ở đâu lúc 21h?", string loai = LoaiAgent.NPC) => new()
    {
        LoaiAgent = loai,
        MaTaiKhoan = 7,
        MaLuotChoi = 11,
        CauHinh = new CauHinhAIDTO { LoaiAgent = loai, Model = "qwen3:8b", MaxTokens = 700 },
        SystemPrompt = "Bạn là quản gia.",
        TinNhans = new List<LlmMessage> { LlmMessage.CuaNguoiDung(cauHoi) },
    };
}

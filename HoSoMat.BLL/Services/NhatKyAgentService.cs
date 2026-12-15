using System.Diagnostics;
using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.DAL.Entities;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Dịch vụ hệ thống cho tầng AI: đọc cấu hình model của từng loại agent, ghi nhật ký AgentLog
/// và kiểm tra hạn mức gọi AI trong ngày. Được agent gọi thay cho người dùng nên không kiểm tra vai trò.
/// </summary>
public class NhatKyAgentService : INhatKyAgentService
{
    /// <summary>Độ dài tối đa (ký tự) của DauVao/KetQua khi ghi nhật ký, đã tính cả hậu tố lược bớt.</summary>
    public const int DoDaiNoiDungToiDa = 4000;

    /// <summary>Hậu tố thêm vào cuối nội dung bị cắt bớt.</summary>
    public const string HauToLuocBot = "…(đã lược bớt)";

    // Độ dài các cột VARCHAR của bảng AgentLog (database/schema.sql).
    private const int LoaiAgentDoDaiToiDa = 20;
    private const int ModelDoDaiToiDa = 50;
    private const int TenToolDoDaiToiDa = 50;

    private readonly IUnitOfWorkFactory _uowFactory;

    public NhatKyAgentService(IUnitOfWorkFactory uowFactory)
    {
        _uowFactory = uowFactory ?? throw new ArgumentNullException(nameof(uowFactory));
    }

    /// <summary>
    /// Cấu hình của loại agent; CSDL chưa có thì trả về mặc định
    /// (Ollama, qwen3:8b, 1024 token, 200 lượt/ngày, chờ 60 giây, bật AI).
    /// </summary>
    public async Task<CauHinhAIDTO> LayCauHinhAsync(string loaiAgent, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(loaiAgent) || !LoaiAgent.TatCa.Contains(loaiAgent))
            throw new NghiepVuException($"Loại agent '{loaiAgent}' không hợp lệ.");

        await using var uow = _uowFactory.Tao();
        var cauHinh = await uow.CauHinhAI.LayTheoLoaiAsync(loaiAgent, ct);
        return cauHinh is null ? TaoCauHinhMacDinh(loaiAgent) : MapCauHinh(cauHinh);
    }

    /// <summary>
    /// Ghi một dòng AgentLog. KHÔNG BAO GIỜ ném lỗi ra ngoài: lỗi ghi nhật ký chỉ được in ra cửa sổ Debug
    /// để không làm hỏng lượt chơi. Luôn ghi với <see cref="CancellationToken.None"/> (bỏ qua <paramref name="ct"/>)
    /// để vẫn lưu được nhật ký lỗi khi thao tác của người dùng đã bị hủy hoặc quá thời gian chờ.
    /// </summary>
    public async Task GhiAsync(GhiNhatKyDTO log, CancellationToken ct = default)
    {
        try
        {
            if (log is null)
            {
                Debug.WriteLine("[NhatKyAgentService] Bỏ qua dòng nhật ký rỗng (null).");
                return;
            }

            var dong = new AgentLog
            {
                LoaiAgent = CatNgan(log.LoaiAgent, LoaiAgentDoDaiToiDa),
                MaTaiKhoan = log.MaTaiKhoan,
                MaLuotChoi = log.MaLuotChoi,
                Model = CatNgan(log.Model, ModelDoDaiToiDa),
                TenTool = log.TenTool is null ? null : CatNgan(log.TenTool, TenToolDoDaiToiDa),
                DauVao = LuocBot(log.DauVao),
                KetQua = LuocBot(log.KetQua),
                TokenVao = log.TokenVao,
                TokenRa = log.TokenRa,
                ThoiGianMs = log.ThoiGianMs,
                CoLoi = log.CoLoi,
                ThoiDiem = DateTime.Now
            };

            await using var uow = _uowFactory.Tao();
            uow.Them(dong);
            await uow.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[NhatKyAgentService] Không ghi được AgentLog: {ex}");
        }
    }

    /// <summary>BatAI = 1 và số lượt gọi mô hình hôm nay chưa đạt SoLuotToiDaMoiNgay (thủ tục sp_KiemTraHanMucAI).</summary>
    public async Task<bool> ConLuotAsync(int maTaiKhoan, string loaiAgent, CancellationToken ct = default)
    {
        await using var uow = _uowFactory.Tao();
        return await uow.AgentLog.ConLuotAsync(maTaiKhoan, loaiAgent, ct);
    }

    // ----------------------------------------------------------------------------------
    // Hàm hỗ trợ
    // ----------------------------------------------------------------------------------

    /// <summary>
    /// Nội dung dài hơn 4000 ký tự: giữ phần đầu và thêm hậu tố "…(đã lược bớt)" sao cho tổng độ dài đúng 4000.
    /// </summary>
    private static string? LuocBot(string? noiDung)
    {
        if (noiDung is null || noiDung.Length <= DoDaiNoiDungToiDa)
            return noiDung;

        int soKyTuGiuLai = DoDaiNoiDungToiDa - HauToLuocBot.Length;
        // Không cắt đôi một cặp ký tự UTF-16 (ví dụ emoji) ở vị trí cắt.
        if (char.IsHighSurrogate(noiDung[soKyTuGiuLai - 1]))
            soKyTuGiuLai--;
        return noiDung[..soKyTuGiuLai] + HauToLuocBot;
    }

    /// <summary>Cắt chuỗi cho vừa cột VARCHAR(n) để lỗi độ dài không làm mất cả dòng nhật ký.</summary>
    private static string CatNgan(string? giaTri, int toiDa)
    {
        string s = giaTri ?? "";
        return s.Length <= toiDa ? s : s[..toiDa];
    }

    /// <summary>Cấu hình mặc định khi CSDL chưa có dòng của loại agent.</summary>
    private static CauHinhAIDTO TaoCauHinhMacDinh(string loaiAgent) => new()
    {
        MaCauHinh = 0,
        LoaiAgent = loaiAgent,
        NhaCungCap = NhaCungCapAI.Ollama,
        Model = MacDinhAI.ModelOllama,
        MaxTokens = 1024,
        SoLuotToiDaMoiNgay = 200,
        ThoiGianChoGiay = 60,
        BatAI = true,
        NgayCapNhat = DateTime.Now
    };

    private static CauHinhAIDTO MapCauHinh(CauHinhAI ch) => new()
    {
        MaCauHinh = ch.MaCauHinh,
        LoaiAgent = ch.LoaiAgent,
        NhaCungCap = ch.NhaCungCap,
        Model = ch.Model,
        MaxTokens = ch.MaxTokens,
        SoLuotToiDaMoiNgay = ch.SoLuotToiDaMoiNgay,
        ThoiGianChoGiay = ch.ThoiGianChoGiay,
        BatAI = ch.BatAI,
        NgayCapNhat = ch.NgayCapNhat
    };
}

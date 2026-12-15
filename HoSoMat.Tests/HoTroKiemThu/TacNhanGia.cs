using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;

namespace HoSoMat.Tests.HoTroKiemThu;

// Tác nhân AI giả: ghi lại lời gọi và trả kết quả định sẵn, không gọi mạng.
// Muốn mô phỏng lỗi: đặt thuộc tính Loi; muốn kết quả khác: thay XuLy.

public sealed class NpcAgentGia : INpcAgent
{
    public List<YeuCauNpc> CacYeuCau { get; } = new();
    public Exception? Loi { get; set; }
    public Func<YeuCauNpc, IProgress<string>?, Task<PhanHoiNpcDTO>> XuLy { get; set; }
        = (_, _) => Task.FromResult(new PhanHoiNpcDTO { NoiDung = "Câu trả lời của AI giả." });

    public Task<PhanHoiNpcDTO> TraLoiAsync(YeuCauNpc yeuCau, IProgress<string>? tienTrinh = null,
        CancellationToken ct = default)
    {
        CacYeuCau.Add(yeuCau);
        ct.ThrowIfCancellationRequested();
        return Loi is null ? XuLy(yeuCau, tienTrinh) : Task.FromException<PhanHoiNpcDTO>(Loi);
    }
}

public sealed class TroLyAgentGia : IAssistantAgent
{
    public List<int> CacCapDo { get; } = new();
    public Exception? Loi { get; set; }
    public string NoiDung { get; set; } = "Gợi ý của AI giả.";
    /// <summary>Chạy trong lúc "soạn" gợi ý, vd để mô phỏng người chơi rời trang giữa chừng.</summary>
    public Action? KhiGoi { get; set; }
    public CancellationToken TokenNhanDuoc { get; private set; }

    public Task<string> GoiYAsync(int maTaiKhoan, int maLuotChoi, int capDo, CancellationToken ct = default)
    {
        CacCapDo.Add(capDo);
        TokenNhanDuoc = ct;
        KhiGoi?.Invoke();
        return Loi is null ? Task.FromResult(NoiDung) : Task.FromException<string>(Loi);
    }
}

public sealed class ThamPhanAgentGia : IJudgeAgent
{
    public int SoLanGoi { get; private set; }
    public Exception? Loi { get; set; }
    public DanhGiaDTO KetQua { get; set; } = new() { DiemLapLuan = 80, NhanXet = "Lập luận chặt chẽ." };
    /// <summary>Chạy trong lúc "chấm", vd để mô phỏng thẻ trình duyệt khác nộp kết luận chen vào.</summary>
    public Action? KhiGoi { get; set; }

    public Task<DanhGiaDTO> ChamLapLuanAsync(int maTaiKhoan, int maLuotChoi, CancellationToken ct = default)
    {
        SoLanGoi++;
        KhiGoi?.Invoke();
        return Loi is null ? Task.FromResult(KetQua) : Task.FromException<DanhGiaDTO>(Loi);
    }
}

public sealed class BienKichAgentGia : ICaseWriterAgent
{
    public int SoLanGoi { get; private set; }
    public Exception? Loi { get; set; }
    public VuAnNhapDTO? KetQua { get; set; } = VuAnNhapMau.HopLe();

    public Task<VuAnNhapDTO> SinhBanNhapAsync(int maTaiKhoan, YeuCauSinhVuAnDTO yeuCau, CancellationToken ct = default)
    {
        SoLanGoi++;
        return Loi is null ? Task.FromResult(KetQua!) : Task.FromException<VuAnNhapDTO>(Loi);
    }
}

public sealed class KiemTraKetNoiGia : IKiemTraKetNoiAI
{
    public List<(string NhaCungCap, string Model)> CacLanGoi { get; } = new();
    public Exception? Loi { get; set; }
    public KetQuaKetNoiAIDTO KetQua { get; set; } = new() { ThanhCong = true, ThongDiep = "Kết nối được." };

    public Task<KetQuaKetNoiAIDTO> KiemTraAsync(string nhaCungCap, string model, CancellationToken ct = default)
    {
        CacLanGoi.Add((nhaCungCap, model));
        return Loi is null ? Task.FromResult(KetQua) : Task.FromException<KetQuaKetNoiAIDTO>(Loi);
    }
}

using System.Text;
using HoSoMat.AI.Llm;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;

namespace HoSoMat.AI.Agents;

/// <summary>
/// Agent biên kịch: sinh bản nháp vụ án dạng JSON theo <see cref="SchemaVuAnNhap"/> (structured output, không dùng
/// công cụ). Kết quả chỉ là bản nháp – BLL kiểm tra bằng CaseValidator và biên kịch phải duyệt trước khi dùng.
/// </summary>
public class CaseWriterAgent : AgentBase, ICaseWriterAgent
{
    private readonly PromptBuilder _promptBuilder;

    public CaseWriterAgent(AgentRunner runner, INhatKyAgentService nhatKy, PromptBuilder promptBuilder)
        : base(runner, nhatKy)
    {
        _promptBuilder = promptBuilder ?? throw new ArgumentNullException(nameof(promptBuilder));
    }

    public override string LoaiAgent => HoSoMat.DTO.LoaiAgent.BienKich;

    public async Task<VuAnNhapDTO> SinhBanNhapAsync(int maTaiKhoan, YeuCauSinhVuAnDTO yeuCau, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(yeuCau);
        var tinNhans = new List<LlmMessage> { LlmMessage.CuaNguoiDung(TaoYeuCau(yeuCau)) };

        // Không có ngữ cảnh lượt chơi → không có công cụ; MaLuotChoi trong nhật ký là null
        var lanChay = await ChayAgentAsync(maTaiKhoan, null, _promptBuilder.TaoPromptBienKich(), tinNhans,
            SchemaVuAnNhap.Tao(), null, ct);

        var json = JsonVuAnNhap.BoKhoiMa(BoKhoiSuyNghi(lanChay.KetQua.NoiDung));
        VuAnNhapDTO vuAn;
        try
        {
            vuAn = JsonVuAnNhap.DocJson(json);
        }
        catch (FormatException ex)
        {
            throw new AgentException(
                $"Agent biên kịch trả về dữ liệu sai định dạng ({ex.Message}). Nếu nội dung bị cắt ngang, hãy tăng " +
                "MaxTokens cho agent BienKich trong Cấu hình AI.", ex);
        }

        ChuanHoa(vuAn);
        if (vuAn.NhanVat.Count == 0 && string.IsNullOrWhiteSpace(vuAn.TenVuAn))
            throw new AgentException("Agent biên kịch không sinh được nội dung vụ án (JSON rỗng).");
        return vuAn;
    }

    /// <summary>Tin nhắn yêu cầu gửi cho mô hình (các quy tắc chung nằm trong system prompt bienkich.txt).</summary>
    private static string TaoYeuCau(YeuCauSinhVuAnDTO yeuCau)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Hãy sáng tác một vụ án mới theo yêu cầu sau:");
        sb.AppendLine($"- Bối cảnh: {yeuCau.BoiCanh?.Trim()}");
        sb.AppendLine($"- Thời đại: {(string.IsNullOrWhiteSpace(yeuCau.ThoiDai) ? "Hiện đại" : yeuCau.ThoiDai.Trim())}");
        sb.AppendLine($"- Số nghi phạm (không tính nạn nhân): {yeuCau.SoNghiPham}");
        sb.AppendLine($"- Độ khó: {yeuCau.DoKho}/5");
        if (!string.IsNullOrWhiteSpace(yeuCau.GhiChuThem))
            sb.AppendLine($"- Ghi chú thêm: {yeuCau.GhiChuThem.Trim()}");
        sb.Append("Chỉ trả về một đối tượng JSON đúng schema.");
        return sb.ToString();
    }

    /// <summary>
    /// Dữ liệu từ mô hình không đáng tin: thay null (JSON có thể ghi "null") bằng chuỗi/danh sách rỗng để
    /// CaseValidator và giao diện không gặp NullReferenceException.
    /// </summary>
    private static void ChuanHoa(VuAnNhapDTO v)
    {
        v.TenVuAn ??= "";
        v.TomTat ??= "";
        v.BoiCanh ??= "";
        v.DongCo ??= "";
        v.NhanVat = (v.NhanVat ?? new()).Where(x => x is not null).ToList();
        v.DiaDiem = (v.DiaDiem ?? new()).Where(x => x is not null).ToList();
        v.ManhMoi = (v.ManhMoi ?? new()).Where(x => x is not null).ToList();
        v.DongThoiGian = (v.DongThoiGian ?? new()).Where(x => x is not null).ToList();

        foreach (var nv in v.NhanVat)
        {
            nv.MaTam ??= "";
            nv.HoTen ??= "";
            nv.NgheNghiep ??= "";
            nv.QuanHeNanNhan ??= "";
            nv.TinhCach ??= "";
            nv.CachNoiChuyen ??= "";
            nv.BiMat = (nv.BiMat ?? new()).Where(x => x is not null).ToList();
            nv.KyUc = (nv.KyUc ?? new()).Where(x => x is not null).ToList();
            foreach (var bm in nv.BiMat)
            {
                bm.NoiDung ??= "";
                bm.ManhMoiMoKhoa ??= "";
            }
            foreach (var ku in nv.KyUc)
            {
                ku.ChuDe ??= "";
                ku.NoiDung ??= "";
                ku.ManhMoiDieuKien ??= "";
            }
        }
        foreach (var dd in v.DiaDiem)
        {
            dd.MaTam ??= "";
            dd.TenDiaDiem ??= "";
            dd.MoTa ??= "";
        }
        foreach (var mm in v.ManhMoi)
        {
            mm.MaTam ??= "";
            mm.TenManhMoi ??= "";
            mm.MoTa ??= "";
            mm.Loai ??= "";
            mm.DiaDiem ??= "";
            mm.NhanVatNguon ??= "";
        }
        foreach (var sk in v.DongThoiGian)
        {
            sk.ThoiDiem ??= "";
            sk.MoTa ??= "";
            sk.NhanVat ??= "";
            sk.DiaDiem ??= "";
        }
    }
}

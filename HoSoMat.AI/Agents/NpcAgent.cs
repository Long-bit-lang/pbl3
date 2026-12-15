using HoSoMat.AI.Llm;
using HoSoMat.AI.Tools;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;

namespace HoSoMat.AI.Agents;

/// <summary>
/// Agent nghi phạm: nhập vai một nhân vật, chỉ biết sự thật qua công cụ (tra_cuu_ky_uc, xem_bang_chung,
/// tiet_lo_manh_moi, cap_nhat_thai_do). Prompt chỉ chứa hồ sơ công khai nên dù bị "prompt injection"
/// nhân vật cũng không có thông tin bí mật để tiết lộ.
/// </summary>
public class NpcAgent : AgentBase, INpcAgent
{
    private readonly IDieuTraService _dieuTra;
    private readonly PromptBuilder _promptBuilder;

    public NpcAgent(AgentRunner runner, INhatKyAgentService nhatKy, IDieuTraService dieuTra, PromptBuilder promptBuilder)
        : base(runner, nhatKy)
    {
        _dieuTra = dieuTra ?? throw new ArgumentNullException(nameof(dieuTra));
        _promptBuilder = promptBuilder ?? throw new ArgumentNullException(nameof(promptBuilder));
    }

    public override string LoaiAgent => HoSoMat.DTO.LoaiAgent.NPC;

    protected internal override IReadOnlyList<ITool> TaoTools(NguCanhCongCu nguCanh) => new ITool[]
    {
        new TraCuuKyUcTool(_dieuTra, nguCanh),
        new XemBangChungTool(_dieuTra, nguCanh),
        new TietLoManhMoiTool(_dieuTra, nguCanh),
        new CapNhatThaiDoTool(_dieuTra, nguCanh),
    };

    public async Task<PhanHoiNpcDTO> TraLoiAsync(YeuCauNpc yeuCau, IProgress<string>? tienTrinh = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(yeuCau);
        var nguCanh = new NguCanhCongCu(yeuCau.MaTaiKhoan, yeuCau.MaLuotChoi, yeuCau.MaNhanVat, yeuCau.MaPhien,
            yeuCau.MaManhMoiDinhKem);

        var hoSo = await _dieuTra.LayHoSoNpcAsync(nguCanh, ct);
        var systemPrompt = _promptBuilder.TaoPromptNpc(hoSo);
        var tinNhans = TaoDanhSachTinNhan(hoSo.LichSu ?? new(), yeuCau);
        // Giao diện thấy chữ đã làm sạch ngay trong lúc mô hình đang viết
        var tienTrinhSach = tienTrinh is null ? null : new TienTrinhDaLamSach(tienTrinh, hoSo.HoTen);

        var lanChay = await ChayAgentAsync(yeuCau.MaTaiKhoan, nguCanh, systemPrompt, tinNhans, null, tienTrinhSach, ct);

        var noiDung = LamSachCauTraLoi(lanChay.KetQua.NoiDung, hoSo.HoTen);
        if (noiDung.Length == 0)
            throw new AgentException("Nhân vật chưa đưa ra được câu trả lời hợp lệ.");

        // Thái độ và manh mối mới do BLL bổ sung sau khi agent trả lời
        return new PhanHoiNpcDTO
        {
            NoiDung = noiDung,
            DoTinTuong = hoSo.DoTinTuong,
            DoCangThang = hoSo.DoCangThang,
        };
    }

    /// <summary>
    /// Chuyển lịch sử thẩm vấn thành tin nhắn cho mô hình: tin có bằng chứng thêm dòng
    /// "[Thám tử đưa ra bằng chứng: {tên}]"; gộp các tin liền kề cùng vai; tin đầu tiên phải là của người dùng;
    /// câu hỏi hiện tại (BLL đã lưu trước khi gọi nên thường đã nằm cuối lịch sử) luôn là tin cuối cùng.
    /// </summary>
    internal static List<LlmMessage> TaoDanhSachTinNhan(IReadOnlyList<TinNhanDTO> lichSu, YeuCauNpc yeuCau)
    {
        var danhSach = new List<(VaiTroLlm VaiTro, string NoiDung)>();
        void Them(VaiTroLlm vaiTro, string noiDung)
        {
            if (string.IsNullOrWhiteSpace(noiDung)) return;
            if (danhSach.Count > 0 && danhSach[^1].VaiTro == vaiTro)
                danhSach[^1] = (vaiTro, danhSach[^1].NoiDung + "\n\n" + noiDung.Trim());
            else
                danhSach.Add((vaiTro, noiDung.Trim()));
        }

        var theoThoiGian = lichSu.OrderBy(t => t.ThoiGian).ThenBy(t => t.MaTinNhan).ToList();
        foreach (var tin in theoThoiGian)
        {
            if (tin.NguoiGui == NguoiGuiTinNhan.NPC)
                Them(VaiTroLlm.MoHinh, tin.NoiDung ?? "");
            else
                Them(VaiTroLlm.NguoiDung, GanBangChung(tin.NoiDung ?? "", tin.MaManhMoiDinhKem, tin.TenManhMoiDinhKem));
        }

        // Câu hỏi hiện tại chưa có trong lịch sử thì thêm vào cuối
        var cauHoi = (yeuCau.CauHoi ?? "").Trim();
        var tinCuoi = theoThoiGian.LastOrDefault();
        var daCoCauHoi = tinCuoi is not null
                         && tinCuoi.NguoiGui != NguoiGuiTinNhan.NPC
                         && (tinCuoi.NoiDung ?? "").Trim() == cauHoi;
        if (!daCoCauHoi)
            Them(VaiTroLlm.NguoiDung, GanBangChung(cauHoi, yeuCau.MaManhMoiDinhKem, null));

        // Tin đầu tiên phải là của người dùng (lịch sử bị cắt có thể bắt đầu bằng câu trả lời của nhân vật)
        while (danhSach.Count > 0 && danhSach[0].VaiTro == VaiTroLlm.MoHinh)
            danhSach.RemoveAt(0);
        if (danhSach.Count == 0)
            throw new AgentException("Câu hỏi của thám tử đang trống.");

        return danhSach
            .Select(t => t.VaiTro == VaiTroLlm.MoHinh ? LlmMessage.CuaMoHinh(t.NoiDung) : LlmMessage.CuaNguoiDung(t.NoiDung))
            .ToList();
    }

    private static string GanBangChung(string noiDung, int? maManhMoi, string? tenManhMoi)
    {
        if (maManhMoi is null) return noiDung;
        var dongBangChung = string.IsNullOrWhiteSpace(tenManhMoi)
            ? "[Thám tử đưa ra một bằng chứng]"
            : $"[Thám tử đưa ra bằng chứng: {tenManhMoi.Trim()}]";
        return string.IsNullOrWhiteSpace(noiDung) ? dongBangChung : $"{noiDung.Trim()}\n{dongBangChung}";
    }

    /// <summary>
    /// Làm sạch câu trả lời của mô hình: bỏ khối &lt;think&gt;…&lt;/think&gt;, bỏ tiền tố "Tên nhân vật:" nếu mô hình
    /// tự thêm, bỏ ngoặc kép bao ngoài và khoảng trắng thừa.
    /// </summary>
    public static string LamSachCauTraLoi(string? noiDung, string? hoTen)
    {
        var s = BoKhoiSuyNghi(noiDung);
        s = BoTienToTenNhanVat(s, hoTen);
        s = BoNgoacKepBaoNgoai(s);
        return s.Trim();
    }

    /// <summary>Bỏ tiền tố kiểu "Phạm Văn Lộc:", "**Lộc**:", "Quản gia Lộc:", "Lộc (quản gia):".</summary>
    private static string BoTienToTenNhanVat(string s, string? hoTen)
    {
        if (string.IsNullOrWhiteSpace(hoTen)) return s;
        var viTri = s.IndexOf(':');
        if (viTri <= 0 || viTri > 60) return s;

        var tienTo = s[..viTri].Trim().Trim('*', '_', '"', '“', '”', '[', ']').Trim();
        if (tienTo.Length == 0 || tienTo.IndexOfAny(new[] { '.', ',', '!', '?', '\n' }) >= 0) return s;

        var hoTenDayDu = hoTen.Trim();
        var tenGoi = hoTenDayDu.Split(' ', StringSplitOptions.RemoveEmptyEntries).Last(); // vd "Lộc"
        var so = StringComparison.OrdinalIgnoreCase;
        var laTenNhanVat = tienTo.Equals(hoTenDayDu, so)
                           || tienTo.StartsWith(hoTenDayDu + " ", so)
                           || tienTo.Equals(tenGoi, so)
                           || tienTo.StartsWith(tenGoi + " (", so)
                           || LaDanhXungCongTen(tienTo, tenGoi);
        return laTenNhanVat ? s[(viTri + 1)..].TrimStart('*', '_', ' ').Trim() : s;
    }

    /// <summary>"Quản gia Lộc", "Bà Hạnh" là tiền tố tên; "Tôi là Hạnh" thì không (đó là lời thoại).</summary>
    private static bool LaDanhXungCongTen(string tienTo, string tenGoi)
    {
        if (!tienTo.EndsWith(" " + tenGoi, StringComparison.OrdinalIgnoreCase)) return false;
        var danhXung = tienTo[..^(tenGoi.Length + 1)].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return danhXung.Length is > 0 and <= 2
               && !danhXung.Any(t => t.Equals("là", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Bọc IProgress của giao diện: mỗi đoạn văn bản được làm sạch trước khi hiển thị.</summary>
    private sealed class TienTrinhDaLamSach : IProgress<string>
    {
        private readonly IProgress<string> _dich;
        private readonly string _hoTen;

        public TienTrinhDaLamSach(IProgress<string> dich, string hoTen)
        {
            _dich = dich;
            _hoTen = hoTen;
        }

        public void Report(string value) => _dich.Report(LamSachCauTraLoi(value, _hoTen));
    }
}

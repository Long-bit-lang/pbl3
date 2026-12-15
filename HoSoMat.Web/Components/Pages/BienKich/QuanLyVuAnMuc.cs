using System.Globalization;
using HoSoMat.BLL.Services;
using HoSoMat.BLL.Validators;
using HoSoMat.DTO;

namespace HoSoMat.Web.Components.Pages.BienKich;

/// <summary>Nút "+ Thêm …" của một form: nhãn và cách tạo form trống tương ứng.</summary>
public sealed record QuanLyVuAnThem(string Nhan, Func<QuanLyVuAnMuc> TaoMoi);

/// <summary>
/// Form đang mở ở thẻ bên phải của Quản lý vụ án: một mục của vụ án (sửa hay thêm mới) hoặc form của nút nhóm. Chỉ
/// giữ mã và giá trị đang nhập; danh sách lựa chọn (manh mối, địa điểm, nhân vật) lấy từ vụ án vừa đọc mỗi lần vẽ, nên
/// form được giữ lại qua một lần đọc lại không dùng lựa chọn cũ.
/// </summary>
public abstract class QuanLyVuAnMuc
{
    private string?[] _anhChup = [];

    public abstract string TieuDe { get; }

    /// <summary>Đang thêm mới: mục chưa có trong CSDL.</summary>
    public virtual bool LaMoi => false;

    public virtual bool CoTheLuu => true;

    /// <summary>Câu hỏi trước khi xóa (tên theo bản đã lưu, không theo chữ đang sửa); null: form không có nút Xóa.</summary>
    public virtual string? CauHoiXoa => null;

    public bool CoTheXoa => !LaMoi && CauHoiXoa is not null;

    /// <summary>Khác lúc mở form. So với ảnh chụp nên sửa rồi gõ lại như cũ thì không còn là đã sửa.</summary>
    public bool DaSua => !_anhChup.SequenceEqual(GiaTri());

    public bool CoTheHuy => LaMoi || DaSua;

    /// <summary>Nút nhóm chứa mục: được chọn sau khi xóa mục.</summary>
    public virtual string? KhoaCha => null;

    public IReadOnlyList<QuanLyVuAnThem> DsThem { get; init; } = [];

    /// <summary>Lấy giá trị hiện tại làm mốc của <see cref="DaSua"/> (lúc form được mở).</summary>
    public void ChupAnh() => _anhChup = GiaTri();

    /// <summary>Lỗi nhập thấy ngay ở trình duyệt (Tuổi, Thời điểm), kiểm tra trước khi gọi BLL; null nếu không có.</summary>
    public virtual string? KiemTra() => null;

    /// <summary>Mục còn trong vụ án vừa đọc lại (thẻ khác có thể đã xóa nó hay nhân vật chứa nó).</summary>
    public virtual bool ConTrong(VuAnDTO vuAn) => true;

    /// <summary>Ghi xuống CSDL (BLL tự cắt khoảng trắng); trả khóa nút cần chọn sau khi đọc lại vụ án.</summary>
    public virtual Task<string> LuuAsync(CaseService cases, CancellationToken ct) => throw new NotSupportedException();

    public virtual Task XoaAsync(CaseService cases, CancellationToken ct) => throw new NotSupportedException();

    /// <summary>Mọi giá trị người dùng sửa được, dạng chuỗi để so với ảnh chụp.</summary>
    protected abstract string?[] GiaTri();

    // Ô nhiều dòng: trình duyệt gửi "\n" trong khi CSDL có thể giữ "\r\n" – cùng nội dung thì không tính là đã sửa.
    protected static string Chuan(string s) => s.ReplaceLineEndings("\n");

    protected static string? Chuan(int? so) => so?.ToString(CultureInfo.InvariantCulture);

    protected static string Chuan(bool co) => co ? "1" : "0";

    /// <summary>Ô không bắt buộc để trống thì gửi null.</summary>
    protected static string? RongThanhNull(string s) => string.IsNullOrWhiteSpace(s) ? null : s;

    /// <summary>Sửa mục đã có (<paramref name="ma"/> khác null) hay thêm mới; trả khóa nút của mục, vd "bm:12".</summary>
    protected static async Task<string> GhiAsync(string loai, int? ma, Func<Task> capNhat, Func<Task<int>> them)
    {
        if (ma is int m)
        {
            await capNhat();
            return $"{loai}:{m}";
        }
        return $"{loai}:{await them()}";
    }
}

/// <summary>Form của nút nhóm: lời giải thích, số mục và nút thêm; không lưu, không xóa.</summary>
public sealed class QuanLyVuAnMucNhom(string tieuDe, string moTa, int soMuc) : QuanLyVuAnMuc
{
    public override string TieuDe => tieuDe;
    public string MoTa => moTa;
    public string TinhTrang => soMuc == 0 ? "Chưa có mục nào." : $"Đang có {soMuc} mục. Chọn một mục trên cây để sửa.";
    public override bool CoTheLuu => false;
    protected override string?[] GiaTri() => [];
}

/// <summary>Thông tin chung và đáp án của vụ án; vuAn null là form "Vụ án mới". Vụ án xóa ở thanh công cụ.</summary>
public sealed class QuanLyVuAnMucThongTin : QuanLyVuAnMuc
{
    private readonly int? _maVuAn;

    public QuanLyVuAnMucThongTin(VuAnDTO? vuAn)
    {
        if (vuAn is null)
            return;
        _maVuAn = vuAn.MaVuAn;
        TenVuAn = vuAn.TenVuAn;
        TomTat = vuAn.TomTat;
        BoiCanh = vuAn.BoiCanh;
        DoKho = vuAn.DoKho;
        MaHungThu = vuAn.MaHungThu;
        DongCo = vuAn.DongCo ?? "";
    }

    public string TenVuAn { get; set; } = "";
    public string TomTat { get; set; } = "";
    public string BoiCanh { get; set; } = "";
    public int DoKho { get; set; } = 3;
    public int? MaHungThu { get; set; }
    public string DongCo { get; set; } = "";

    /// <summary>Mã vụ án vừa tạo, sau khi form "Vụ án mới" lưu được.</summary>
    public int? MaVuAnDaTao { get; private set; }

    public override string TieuDe => LaMoi ? "Vụ án mới" : "Thông tin chung";
    public override bool LaMoi => _maVuAn is null;

    public override async Task<string> LuuAsync(CaseService cases, CancellationToken ct)
    {
        var dto = new VuAnDTO
        {
            MaVuAn = _maVuAn ?? 0,
            TenVuAn = TenVuAn,
            TomTat = TomTat,
            BoiCanh = BoiCanh,
            DoKho = DoKho,
            // Vụ án mới chưa có nhân vật nên chưa chọn được hung thủ (BLL cũng bỏ qua khi tạo): không gửi gì.
            MaHungThu = LaMoi ? null : MaHungThu,
            DongCo = RongThanhNull(DongCo),
        };
        if (_maVuAn is null)
            MaVuAnDaTao = (await cases.TaoVuAnAsync(dto, ct)).MaVuAn;
        else
            await cases.CapNhatVuAnAsync(dto, ct);
        return "tt";
    }

    protected override string?[] GiaTri()
        => [Chuan(TenVuAn), Chuan(TomTat), Chuan(BoiCanh), Chuan(DoKho), Chuan(MaHungThu), Chuan(DongCo)];
}

public sealed class QuanLyVuAnMucNhanVat : QuanLyVuAnMuc
{
    private readonly int _maVuAn;
    private readonly int? _maNhanVat;
    private readonly string _tenDaLuu = "";

    public QuanLyVuAnMucNhanVat(int maVuAn, NhanVatDTO? nhanVat)
    {
        _maVuAn = maVuAn;
        if (nhanVat is null)
            return;
        _maNhanVat = nhanVat.MaNhanVat;
        _tenDaLuu = HoTen = nhanVat.HoTen;
        Tuoi = nhanVat.Tuoi?.ToString(CultureInfo.InvariantCulture) ?? "";
        NgheNghiep = nhanVat.NgheNghiep ?? "";
        QuanHeNanNhan = nhanVat.QuanHeNanNhan ?? "";
        TinhCach = nhanVat.TinhCach;
        CachNoiChuyen = nhanVat.CachNoiChuyen;
        LaNanNhan = nhanVat.LaNanNhan;
        HinhAnh = nhanVat.HinhAnh ?? "";
    }

    public int? MaNhanVat => _maNhanVat;
    public string HoTen { get; set; } = "";
    public string Tuoi { get; set; } = ""; // chuỗi như WPF: ô trống là "không rõ"
    public string NgheNghiep { get; set; } = "";
    public string QuanHeNanNhan { get; set; } = "";
    public string TinhCach { get; set; } = "";
    public string CachNoiChuyen { get; set; } = "";
    public bool LaNanNhan { get; set; }
    public string HinhAnh { get; set; } = "";

    public override string TieuDe => LaMoi ? "Nhân vật mới" : "Nhân vật";
    public override bool LaMoi => _maNhanVat is null;
    public override string KhoaCha => "g:nv";

    public override string CauHoiXoa
        => $"Xóa nhân vật \"{_tenDaLuu}\" cùng toàn bộ bí mật và ký ức của nhân vật này?\n" +
           "Các lượt chơi thử của bạn ở vụ án này cũng bị xóa.\nThao tác không thể hoàn tác.";

    public override string? KiemTra() => DocTuoi(out _) ? null : "Tuổi phải là số nguyên (để trống nếu không rõ).";

    public override bool ConTrong(VuAnDTO vuAn)
        => _maNhanVat is not int ma || vuAn.NhanVats.Exists(n => n.MaNhanVat == ma);

    public override Task<string> LuuAsync(CaseService cases, CancellationToken ct)
    {
        DocTuoi(out var tuoi);
        var dto = new NhanVatDTO
        {
            MaNhanVat = _maNhanVat ?? 0,
            MaVuAn = _maVuAn,
            HoTen = HoTen,
            Tuoi = tuoi,
            NgheNghiep = RongThanhNull(NgheNghiep),
            QuanHeNanNhan = RongThanhNull(QuanHeNanNhan),
            TinhCach = TinhCach,
            CachNoiChuyen = CachNoiChuyen,
            LaNanNhan = LaNanNhan,
            HinhAnh = RongThanhNull(HinhAnh),
        };
        return GhiAsync("nv", _maNhanVat, () => cases.CapNhatNhanVatAsync(dto, ct),
            async () => (await cases.ThemNhanVatAsync(dto, ct)).MaNhanVat);
    }

    public override Task XoaAsync(CaseService cases, CancellationToken ct) => cases.XoaNhanVatAsync(_maNhanVat!.Value, ct);

    protected override string?[] GiaTri()
        => [Chuan(HoTen), Chuan(Tuoi), Chuan(NgheNghiep), Chuan(QuanHeNanNhan), Chuan(TinhCach), Chuan(CachNoiChuyen),
            Chuan(LaNanNhan), Chuan(HinhAnh)];

    // Ô trống = không rõ tuổi (null); còn lại phải là số nguyên, khoảng 1–150 do BLL kiểm tra.
    private bool DocTuoi(out int? tuoi)
    {
        tuoi = null;
        if (string.IsNullOrWhiteSpace(Tuoi))
            return true;
        if (!int.TryParse(Tuoi.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var so))
            return false;
        tuoi = so;
        return true;
    }
}

public sealed class QuanLyVuAnMucBiMat : QuanLyVuAnMuc
{
    private readonly int? _maBiMat;

    public QuanLyVuAnMucBiMat(int maNhanVat, BiMatDTO? biMat)
    {
        MaNhanVat = maNhanVat;
        if (biMat is null)
            return;
        _maBiMat = biMat.MaBiMat;
        NoiDung = biMat.NoiDung;
        MucDo = biMat.MucDo;
        MaManhMoiMoKhoa = biMat.MaManhMoiMoKhoa;
    }

    public int MaNhanVat { get; }
    public string NoiDung { get; set; } = "";
    public int MucDo { get; set; } = 1;
    public int? MaManhMoiMoKhoa { get; set; }

    public override string TieuDe => LaMoi ? "Bí mật mới" : "Bí mật";
    public override bool LaMoi => _maBiMat is null;
    public override string KhoaCha => $"g:bm:{MaNhanVat}";
    public override string CauHoiXoa => "Xóa bí mật này?\nThao tác không thể hoàn tác.";

    public override bool ConTrong(VuAnDTO vuAn)
        => vuAn.NhanVats.Find(n => n.MaNhanVat == MaNhanVat) is { } nhanVat
           && (_maBiMat is not int ma || nhanVat.BiMats.Exists(b => b.MaBiMat == ma));

    public override Task<string> LuuAsync(CaseService cases, CancellationToken ct)
    {
        var dto = new BiMatDTO
        {
            MaBiMat = _maBiMat ?? 0,
            MaNhanVat = MaNhanVat,
            NoiDung = NoiDung,
            MucDo = MucDo,
            MaManhMoiMoKhoa = MaManhMoiMoKhoa,
        };
        return GhiAsync("bm", _maBiMat, () => cases.CapNhatBiMatAsync(dto, ct),
            async () => (await cases.ThemBiMatAsync(dto, ct)).MaBiMat);
    }

    public override Task XoaAsync(CaseService cases, CancellationToken ct) => cases.XoaBiMatAsync(_maBiMat!.Value, ct);

    protected override string?[] GiaTri() => [Chuan(NoiDung), Chuan(MucDo), Chuan(MaManhMoiMoKhoa)];
}

public sealed class QuanLyVuAnMucKyUc : QuanLyVuAnMuc
{
    private readonly int? _maKyUc;

    public QuanLyVuAnMucKyUc(int maNhanVat, KyUcDTO? kyUc)
    {
        MaNhanVat = maNhanVat;
        if (kyUc is null)
            return;
        _maKyUc = kyUc.MaKyUc;
        ChuDe = kyUc.ChuDe;
        NoiDung = kyUc.NoiDung;
        LaSuThat = kyUc.LaSuThat;
        MaManhMoiDieuKien = kyUc.MaManhMoiDieuKien;
    }

    public int MaNhanVat { get; }
    public string ChuDe { get; set; } = "";
    public string NoiDung { get; set; } = "";
    public bool LaSuThat { get; set; } = true;
    public int? MaManhMoiDieuKien { get; set; }

    public override string TieuDe => LaMoi ? "Ký ức mới" : "Ký ức";
    public override bool LaMoi => _maKyUc is null;
    public override string KhoaCha => $"g:ku:{MaNhanVat}";
    public override string CauHoiXoa => "Xóa ký ức này?\nThao tác không thể hoàn tác.";

    public override bool ConTrong(VuAnDTO vuAn)
        => vuAn.NhanVats.Find(n => n.MaNhanVat == MaNhanVat) is { } nhanVat
           && (_maKyUc is not int ma || nhanVat.KyUcs.Exists(k => k.MaKyUc == ma));

    public override Task<string> LuuAsync(CaseService cases, CancellationToken ct)
    {
        var dto = new KyUcDTO
        {
            MaKyUc = _maKyUc ?? 0,
            MaNhanVat = MaNhanVat,
            ChuDe = ChuDe,
            NoiDung = NoiDung,
            LaSuThat = LaSuThat,
            MaManhMoiDieuKien = MaManhMoiDieuKien,
        };
        return GhiAsync("ku", _maKyUc, () => cases.CapNhatKyUcAsync(dto, ct),
            async () => (await cases.ThemKyUcAsync(dto, ct)).MaKyUc);
    }

    public override Task XoaAsync(CaseService cases, CancellationToken ct) => cases.XoaKyUcAsync(_maKyUc!.Value, ct);

    protected override string?[] GiaTri()
        => [Chuan(ChuDe), Chuan(NoiDung), Chuan(LaSuThat), Chuan(MaManhMoiDieuKien)];
}

public sealed class QuanLyVuAnMucDiaDiem : QuanLyVuAnMuc
{
    private readonly int _maVuAn;
    private readonly int? _maDiaDiem;
    private readonly string _tenDaLuu = "";

    public QuanLyVuAnMucDiaDiem(int maVuAn, DiaDiemDTO? diaDiem)
    {
        _maVuAn = maVuAn;
        if (diaDiem is null)
            return;
        _maDiaDiem = diaDiem.MaDiaDiem;
        _tenDaLuu = TenDiaDiem = diaDiem.TenDiaDiem;
        MoTa = diaDiem.MoTa ?? "";
        HinhAnh = diaDiem.HinhAnh ?? "";
    }

    public string TenDiaDiem { get; set; } = "";
    public string MoTa { get; set; } = "";
    public string HinhAnh { get; set; } = "";

    public override string TieuDe => LaMoi ? "Địa điểm mới" : "Địa điểm";
    public override bool LaMoi => _maDiaDiem is null;
    public override string KhoaCha => "g:dd";
    public override string CauHoiXoa => $"Xóa địa điểm \"{_tenDaLuu}\"?\nThao tác không thể hoàn tác.";

    public override bool ConTrong(VuAnDTO vuAn)
        => _maDiaDiem is not int ma || vuAn.DiaDiems.Exists(d => d.MaDiaDiem == ma);

    public override Task<string> LuuAsync(CaseService cases, CancellationToken ct)
    {
        var dto = new DiaDiemDTO
        {
            MaDiaDiem = _maDiaDiem ?? 0,
            MaVuAn = _maVuAn,
            TenDiaDiem = TenDiaDiem,
            MoTa = RongThanhNull(MoTa),
            HinhAnh = RongThanhNull(HinhAnh),
        };
        return GhiAsync("dd", _maDiaDiem, () => cases.CapNhatDiaDiemAsync(dto, ct),
            async () => (await cases.ThemDiaDiemAsync(dto, ct)).MaDiaDiem);
    }

    public override Task XoaAsync(CaseService cases, CancellationToken ct) => cases.XoaDiaDiemAsync(_maDiaDiem!.Value, ct);

    protected override string?[] GiaTri() => [Chuan(TenDiaDiem), Chuan(MoTa), Chuan(HinhAnh)];
}

public sealed class QuanLyVuAnMucManhMoi : QuanLyVuAnMuc
{
    private readonly int _maVuAn;
    private readonly int? _maManhMoi;
    private readonly string _tenDaLuu = "";

    public QuanLyVuAnMucManhMoi(int maVuAn, ManhMoiDTO? manhMoi)
    {
        _maVuAn = maVuAn;
        if (manhMoi is null)
            return;
        _maManhMoi = manhMoi.MaManhMoi;
        _tenDaLuu = TenManhMoi = manhMoi.TenManhMoi;
        MoTa = manhMoi.MoTa;
        Loai = manhMoi.Loai;
        MaDiaDiem = manhMoi.MaDiaDiem;
        MaNguonDaLuu = MaNhanVatNguon = manhMoi.MaNhanVatNguon;
        LaBatBuoc = manhMoi.LaBatBuoc;
    }

    public string TenManhMoi { get; set; } = "";
    public string MoTa { get; set; } = "";
    public string Loai { get; set; } = LoaiManhMoi.VatChung;
    public int? MaDiaDiem { get; set; }
    public int? MaNhanVatNguon { get; set; }
    public bool LaBatBuoc { get; set; }

    /// <summary>Nhân vật nguồn đã lưu: vẫn được liệt kê (kèm "(nạn nhân)") nếu là nạn nhân, để giữ dữ liệu cũ.</summary>
    public int? MaNguonDaLuu { get; }

    public override string TieuDe => LaMoi ? "Manh mối mới" : "Manh mối";
    public override bool LaMoi => _maManhMoi is null;
    public override string KhoaCha => "g:mm";
    public override string CauHoiXoa => $"Xóa manh mối \"{_tenDaLuu}\"?\nThao tác không thể hoàn tác.";

    public override bool ConTrong(VuAnDTO vuAn)
        => _maManhMoi is not int ma || vuAn.ManhMois.Exists(m => m.MaManhMoi == ma);

    public override Task<string> LuuAsync(CaseService cases, CancellationToken ct)
    {
        var dto = new ManhMoiDTO
        {
            MaManhMoi = _maManhMoi ?? 0,
            MaVuAn = _maVuAn,
            TenManhMoi = TenManhMoi,
            MoTa = MoTa,
            Loai = Loai,
            MaDiaDiem = MaDiaDiem,
            MaNhanVatNguon = MaNhanVatNguon,
            LaBatBuoc = LaBatBuoc,
        };
        return GhiAsync("mm", _maManhMoi, () => cases.CapNhatManhMoiAsync(dto, ct),
            async () => (await cases.ThemManhMoiAsync(dto, ct)).MaManhMoi);
    }

    public override Task XoaAsync(CaseService cases, CancellationToken ct) => cases.XoaManhMoiAsync(_maManhMoi!.Value, ct);

    protected override string?[] GiaTri()
        => [Chuan(TenManhMoi), Chuan(MoTa), Loai, Chuan(MaDiaDiem), Chuan(MaNhanVatNguon), Chuan(LaBatBuoc)];
}

public sealed class QuanLyVuAnMucSuKien : QuanLyVuAnMuc
{
    private readonly int _maVuAn;
    private readonly int? _maSuKien;

    public QuanLyVuAnMucSuKien(int maVuAn, SuKienDTO? suKien)
    {
        _maVuAn = maVuAn;
        if (suKien is null)
            return;
        _maSuKien = suKien.MaSuKien;
        ThoiDiem = suKien.ThoiDiem.ToString("HH:mm", CultureInfo.InvariantCulture);
        MoTa = suKien.MoTa;
        MaNhanVat = suKien.MaNhanVat;
        MaDiaDiem = suKien.MaDiaDiem;
        LaSuThat = suKien.LaSuThat;
    }

    /// <summary>Ô chữ "HH:mm" (không dùng input type=time: có máy hiện SA/CH theo ngôn ngữ).</summary>
    public string ThoiDiem { get; set; } = "";
    public string MoTa { get; set; } = "";
    public int? MaNhanVat { get; set; }
    public int? MaDiaDiem { get; set; }
    public bool LaSuThat { get; set; } = true;

    public override string TieuDe => LaMoi ? "Sự kiện mới" : "Sự kiện trong dòng thời gian";
    public override bool LaMoi => _maSuKien is null;
    public override string KhoaCha => "g:sk";
    public override string CauHoiXoa => "Xóa sự kiện này khỏi dòng thời gian?\nThao tác không thể hoàn tác.";

    public override string? KiemTra()
        => CaseValidator.ThuDocThoiDiem(ThoiDiem, out _) ? null : "Thời điểm phải có dạng HH:mm, ví dụ 21:15.";

    public override bool ConTrong(VuAnDTO vuAn)
        => _maSuKien is not int ma || vuAn.DongThoiGians.Exists(s => s.MaSuKien == ma);

    public override Task<string> LuuAsync(CaseService cases, CancellationToken ct)
    {
        CaseValidator.ThuDocThoiDiem(ThoiDiem, out var thoiDiem); // đã kiểm tra ở KiemTra()
        var dto = new SuKienDTO
        {
            MaSuKien = _maSuKien ?? 0,
            MaVuAn = _maVuAn,
            ThoiDiem = thoiDiem,
            MoTa = MoTa,
            MaNhanVat = MaNhanVat,
            MaDiaDiem = MaDiaDiem,
            LaSuThat = LaSuThat,
        };
        return GhiAsync("sk", _maSuKien, () => cases.CapNhatSuKienAsync(dto, ct),
            async () => (await cases.ThemSuKienAsync(dto, ct)).MaSuKien);
    }

    public override Task XoaAsync(CaseService cases, CancellationToken ct) => cases.XoaSuKienAsync(_maSuKien!.Value, ct);

    protected override string?[] GiaTri()
        => [Chuan(ThoiDiem), Chuan(MoTa), Chuan(MaNhanVat), Chuan(MaDiaDiem), Chuan(LaSuThat)];
}

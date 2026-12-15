using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.BLL.Validators;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;

namespace HoSoMat.GUI.ViewModels;

// Các form chi tiết của màn hình Quản lý vụ án: mỗi loại nút trên cây một lớp, View chọn DataTemplate theo kiểu.
// Trong ComboBox, mã 0 nghĩa là "không chọn" (SelectedValue của WPF không chọn được mục có giá trị null).

public sealed record QuanLyVuAnLuaChon(int Ma, string Ten)
{
    public override string ToString() => Ten;
}

public sealed record QuanLyVuAnLuaChonMa(string Ma, string Ten)
{
    public override string ToString() => Ten;
}

public enum QuanLyVuAnLoaiMuc { DiaDiem, NhanVat, BiMat, KyUc, ManhMoi, SuKien }

/// <summary>Một nút "Thêm …"; MaNhanVat chỉ dùng cho bí mật và ký ức.</summary>
public sealed record QuanLyVuAnThem(string Nhan, QuanLyVuAnLoaiMuc Loai, int MaNhanVat = 0);

/// <summary>Lớp cơ sở của form chi tiết.</summary>
public abstract partial class QuanLyVuAnForm : ObservableObject
{
    private bool _theoDoi;

    public abstract string TieuDeForm { get; }

    /// <summary>true: đang thêm mới (chưa có trong CSDL).</summary>
    public bool LaMoi { get; init; }

    public virtual bool CoTheLuu => true;
    public virtual bool CoTheXoa => !LaMoi;
    public virtual string CauHoiXoa => "";
    public List<QuanLyVuAnThem> DsThem { get; } = new();

    /// <summary>Người dùng đã sửa gì đó mà chưa lưu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CoTheHuy))]
    private bool _daSua;

    public bool CoTheHuy => LaMoi || DaSua;

    /// <summary>Gọi sau khi điền dữ liệu ban đầu.</summary>
    public void BatDauTheoDoi() => _theoDoi = true;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_theoDoi && e.PropertyName is not (nameof(DaSua) or nameof(CoTheHuy))) DaSua = true;
    }

    /// <summary>Thêm hoặc cập nhật; trả về khóa nút cần chọn sau khi tải lại.</summary>
    public abstract Task<string> LuuAsync(CaseService dichVu);

    public virtual Task XoaAsync(CaseService dichVu) => Task.CompletedTask;

    protected static int? MaHoacNull(int ma) => ma == 0 ? null : ma;

    protected static string? RongThanhNull(string s) => string.IsNullOrWhiteSpace(s) ? null : s;

    protected static List<QuanLyVuAnLuaChon> DsLuaChon(IEnumerable<QuanLyVuAnLuaChon> muc, string nhanKhongChon)
        => muc.Prepend(new QuanLyVuAnLuaChon(0, nhanKhongChon)).ToList();

    protected static List<QuanLyVuAnLuaChon> DsManhMoiCuaVuAn(VuAnDTO vuAn)
        => DsLuaChon(vuAn.ManhMois.Select(m => new QuanLyVuAnLuaChon(m.MaManhMoi, m.TenManhMoi)), "(Không cần manh mối)");

    protected static List<QuanLyVuAnLuaChon> DsNhanVatCuaVuAn(VuAnDTO vuAn)
        => DsLuaChon(vuAn.NhanVats.Select(n => new QuanLyVuAnLuaChon(n.MaNhanVat, n.HoTen)), "(Không có)");

    protected static List<QuanLyVuAnLuaChon> DsDiaDiemCuaVuAn(VuAnDTO vuAn)
        => DsLuaChon(vuAn.DiaDiems.Select(d => new QuanLyVuAnLuaChon(d.MaDiaDiem, d.TenDiaDiem)), "(Không có)");
}

/// <summary>Nút nhóm (Địa điểm, Nhân vật, …): chỉ có lời giải thích và nút thêm.</summary>
public sealed class QuanLyVuAnFormNhom : QuanLyVuAnForm
{
    private readonly string _ten;

    public QuanLyVuAnFormNhom(string ten, string moTa, int soMuc, QuanLyVuAnThem them)
    {
        _ten = ten;
        MoTa = moTa;
        TinhTrang = soMuc == 0 ? "Chưa có mục nào." : $"Đang có {soMuc} mục. Chọn một mục trên cây để sửa.";
        DsThem.Add(them);
    }

    public override string TieuDeForm => _ten;
    public override bool CoTheLuu => false;
    public override bool CoTheXoa => false;
    public string MoTa { get; }
    public string TinhTrang { get; }

    public override Task<string> LuuAsync(CaseService dichVu) => throw new NotSupportedException();
}

public sealed partial class QuanLyVuAnFormThongTin : QuanLyVuAnForm
{
    public QuanLyVuAnFormThongTin(VuAnDTO? vuAn)
    {
        LaMoi = vuAn is null;
        MaVuAn = vuAn?.MaVuAn ?? 0;
        _tenVuAn = vuAn?.TenVuAn ?? "";
        _tomTat = vuAn?.TomTat ?? "";
        _boiCanh = vuAn?.BoiCanh ?? "";
        _doKho = vuAn?.DoKho ?? 3;
        _maHungThu = vuAn?.MaHungThu ?? 0;
        _dongCo = vuAn?.DongCo ?? "";
        DsHungThu = DsLuaChon(
            (vuAn?.NhanVats ?? new()).Where(n => !n.LaNanNhan).Select(n => new QuanLyVuAnLuaChon(n.MaNhanVat, n.HoTen)),
            "(Chưa chọn)");
    }

    /// <summary>0 cho tới khi vụ án mới được lưu.</summary>
    public int MaVuAn { get; private set; }

    public override string TieuDeForm => LaMoi ? "Vụ án mới" : "Thông tin chung";
    public override bool CoTheXoa => false;   // xóa bằng nút "Xóa vụ án" trên thanh công cụ

    public List<QuanLyVuAnLuaChon> DsDoKho { get; } =
        Enumerable.Range(1, 5).Select(i => new QuanLyVuAnLuaChon(i, $"{i} – {new string('★', i)}")).ToList();

    public List<QuanLyVuAnLuaChon> DsHungThu { get; }

    [ObservableProperty] private string _tenVuAn;
    [ObservableProperty] private string _tomTat;
    [ObservableProperty] private string _boiCanh;
    [ObservableProperty] private int _doKho;
    [ObservableProperty] private int _maHungThu;
    [ObservableProperty] private string _dongCo;

    public override async Task<string> LuuAsync(CaseService dichVu)
    {
        var dto = new VuAnDTO
        {
            MaVuAn = MaVuAn,
            TenVuAn = TenVuAn,
            TomTat = TomTat,
            BoiCanh = BoiCanh,
            DoKho = DoKho,
            MaHungThu = MaHoacNull(MaHungThu),
            DongCo = RongThanhNull(DongCo),
        };
        if (MaVuAn == 0) MaVuAn = (await dichVu.TaoVuAnAsync(dto)).MaVuAn;
        else await dichVu.CapNhatVuAnAsync(dto);
        return "tt";
    }
}

public sealed partial class QuanLyVuAnFormNhanVat : QuanLyVuAnForm
{
    private readonly int _maNhanVat;
    private readonly int _maVuAn;
    private readonly string _tenCu;

    public QuanLyVuAnFormNhanVat(int maVuAn, NhanVatDTO? nv, bool laHungThu = false)
    {
        LaMoi = nv is null;
        _maVuAn = maVuAn;
        _maNhanVat = nv?.MaNhanVat ?? 0;
        _tenCu = nv?.HoTen ?? "";
        LaHungThu = laHungThu;
        _hoTen = _tenCu;
        _tuoi = nv?.Tuoi?.ToString(CultureInfo.InvariantCulture) ?? "";
        _ngheNghiep = nv?.NgheNghiep ?? "";
        _quanHeNanNhan = nv?.QuanHeNanNhan ?? "";
        _tinhCach = nv?.TinhCach ?? "";
        _cachNoiChuyen = nv?.CachNoiChuyen ?? "";
        _laNanNhan = nv?.LaNanNhan ?? false;
        _hinhAnh = nv?.HinhAnh ?? "";
    }

    public override string TieuDeForm => LaMoi ? "Nhân vật mới" : "Nhân vật";
    public override string CauHoiXoa =>
        $"Xóa nhân vật \"{_tenCu}\" cùng toàn bộ bí mật và ký ức của nhân vật này?\n" +
        "Các lượt chơi thử của bạn ở vụ án này cũng bị xóa.\nThao tác không thể hoàn tác.";

    public bool LaHungThu { get; }

    [ObservableProperty] private string _hoTen;
    [ObservableProperty] private string _tuoi;
    [ObservableProperty] private string _ngheNghiep;
    [ObservableProperty] private string _quanHeNanNhan;
    [ObservableProperty] private string _tinhCach;
    [ObservableProperty] private string _cachNoiChuyen;
    [ObservableProperty] private bool _laNanNhan;
    [ObservableProperty] private string _hinhAnh;

    public override async Task<string> LuuAsync(CaseService dichVu)
    {
        int? tuoi = null;
        if (!string.IsNullOrWhiteSpace(Tuoi))
        {
            if (!int.TryParse(Tuoi.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var so))
                throw new NghiepVuException("Tuổi phải là số nguyên (để trống nếu không rõ).");
            tuoi = so;
        }

        var dto = new NhanVatDTO
        {
            MaNhanVat = _maNhanVat,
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
        if (LaMoi) return $"nv:{(await dichVu.ThemNhanVatAsync(dto)).MaNhanVat}";
        await dichVu.CapNhatNhanVatAsync(dto);
        return $"nv:{_maNhanVat}";
    }

    public override Task XoaAsync(CaseService dichVu) => dichVu.XoaNhanVatAsync(_maNhanVat);
}

public sealed partial class QuanLyVuAnFormBiMat : QuanLyVuAnForm
{
    private readonly int _maBiMat;
    private readonly int _maNhanVat;

    public QuanLyVuAnFormBiMat(VuAnDTO vuAn, int maNhanVat, BiMatDTO? biMat)
    {
        LaMoi = biMat is null;
        _maNhanVat = maNhanVat;
        _maBiMat = biMat?.MaBiMat ?? 0;
        ChuNhan = "Bí mật của " + vuAn.NhanVats.FirstOrDefault(n => n.MaNhanVat == maNhanVat)?.HoTen;
        _noiDung = biMat?.NoiDung ?? "";
        _mucDo = biMat?.MucDo ?? 1;
        _maManhMoi = biMat?.MaManhMoiMoKhoa ?? 0;
        DsManhMoi = DsManhMoiCuaVuAn(vuAn);
    }

    public override string TieuDeForm => LaMoi ? "Bí mật mới" : "Bí mật";
    public override string CauHoiXoa => "Xóa bí mật này?\nThao tác không thể hoàn tác.";
    public string ChuNhan { get; }

    public List<QuanLyVuAnLuaChon> DsMucDo { get; } = new()
    {
        new(1, "1 – chuyện nhỏ, dễ lộ"),
        new(2, "2 – đáng giấu"),
        new(3, "3 – cốt lõi (bắt buộc có manh mối mở khóa)"),
    };

    public List<QuanLyVuAnLuaChon> DsManhMoi { get; }

    [ObservableProperty] private string _noiDung;
    [ObservableProperty] private int _mucDo;
    [ObservableProperty] private int _maManhMoi;

    public override async Task<string> LuuAsync(CaseService dichVu)
    {
        var dto = new BiMatDTO
        {
            MaBiMat = _maBiMat,
            MaNhanVat = _maNhanVat,
            NoiDung = NoiDung,
            MucDo = MucDo,
            MaManhMoiMoKhoa = MaHoacNull(MaManhMoi),
        };
        if (LaMoi) return $"bm:{(await dichVu.ThemBiMatAsync(dto)).MaBiMat}";
        await dichVu.CapNhatBiMatAsync(dto);
        return $"bm:{_maBiMat}";
    }

    public override Task XoaAsync(CaseService dichVu) => dichVu.XoaBiMatAsync(_maBiMat);
}

public sealed partial class QuanLyVuAnFormKyUc : QuanLyVuAnForm
{
    private readonly int _maKyUc;
    private readonly int _maNhanVat;

    public QuanLyVuAnFormKyUc(VuAnDTO vuAn, int maNhanVat, KyUcDTO? kyUc)
    {
        LaMoi = kyUc is null;
        _maNhanVat = maNhanVat;
        _maKyUc = kyUc?.MaKyUc ?? 0;
        ChuNhan = "Ký ức của " + vuAn.NhanVats.FirstOrDefault(n => n.MaNhanVat == maNhanVat)?.HoTen;
        _chuDe = kyUc?.ChuDe ?? "";
        _noiDung = kyUc?.NoiDung ?? "";
        _laSuThat = kyUc?.LaSuThat ?? true;
        _maManhMoi = kyUc?.MaManhMoiDieuKien ?? 0;
        DsManhMoi = DsManhMoiCuaVuAn(vuAn);
    }

    public override string TieuDeForm => LaMoi ? "Ký ức mới" : "Ký ức";
    public override string CauHoiXoa => "Xóa ký ức này?\nThao tác không thể hoàn tác.";
    public string ChuNhan { get; }
    public List<QuanLyVuAnLuaChon> DsManhMoi { get; }

    [ObservableProperty] private string _chuDe;
    [ObservableProperty] private string _noiDung;
    [ObservableProperty] private bool _laSuThat;
    [ObservableProperty] private int _maManhMoi;

    public override async Task<string> LuuAsync(CaseService dichVu)
    {
        var dto = new KyUcDTO
        {
            MaKyUc = _maKyUc,
            MaNhanVat = _maNhanVat,
            ChuDe = ChuDe,
            NoiDung = NoiDung,
            LaSuThat = LaSuThat,
            MaManhMoiDieuKien = MaHoacNull(MaManhMoi),
        };
        if (LaMoi) return $"ku:{(await dichVu.ThemKyUcAsync(dto)).MaKyUc}";
        await dichVu.CapNhatKyUcAsync(dto);
        return $"ku:{_maKyUc}";
    }

    public override Task XoaAsync(CaseService dichVu) => dichVu.XoaKyUcAsync(_maKyUc);
}

public sealed partial class QuanLyVuAnFormDiaDiem : QuanLyVuAnForm
{
    private readonly int _maDiaDiem;
    private readonly int _maVuAn;
    private readonly string _tenCu;

    public QuanLyVuAnFormDiaDiem(int maVuAn, DiaDiemDTO? diaDiem)
    {
        LaMoi = diaDiem is null;
        _maVuAn = maVuAn;
        _maDiaDiem = diaDiem?.MaDiaDiem ?? 0;
        _tenCu = diaDiem?.TenDiaDiem ?? "";
        _tenDiaDiem = _tenCu;
        _moTa = diaDiem?.MoTa ?? "";
        _hinhAnh = diaDiem?.HinhAnh ?? "";
    }

    public override string TieuDeForm => LaMoi ? "Địa điểm mới" : "Địa điểm";
    public override string CauHoiXoa => $"Xóa địa điểm \"{_tenCu}\"?\nThao tác không thể hoàn tác.";

    [ObservableProperty] private string _tenDiaDiem;
    [ObservableProperty] private string _moTa;
    [ObservableProperty] private string _hinhAnh;

    public override async Task<string> LuuAsync(CaseService dichVu)
    {
        var dto = new DiaDiemDTO
        {
            MaDiaDiem = _maDiaDiem,
            MaVuAn = _maVuAn,
            TenDiaDiem = TenDiaDiem,
            MoTa = RongThanhNull(MoTa),
            HinhAnh = RongThanhNull(HinhAnh),
        };
        if (LaMoi) return $"dd:{(await dichVu.ThemDiaDiemAsync(dto)).MaDiaDiem}";
        await dichVu.CapNhatDiaDiemAsync(dto);
        return $"dd:{_maDiaDiem}";
    }

    public override Task XoaAsync(CaseService dichVu) => dichVu.XoaDiaDiemAsync(_maDiaDiem);
}

public sealed partial class QuanLyVuAnFormManhMoi : QuanLyVuAnForm
{
    private readonly int _maManhMoi;
    private readonly int _maVuAn;
    private readonly string _tenCu;

    public QuanLyVuAnFormManhMoi(VuAnDTO vuAn, ManhMoiDTO? manhMoi)
    {
        LaMoi = manhMoi is null;
        _maVuAn = vuAn.MaVuAn;
        _maManhMoi = manhMoi?.MaManhMoi ?? 0;
        _tenCu = manhMoi?.TenManhMoi ?? "";
        _tenManhMoi = _tenCu;
        _moTa = manhMoi?.MoTa ?? "";
        _loai = manhMoi?.Loai ?? LoaiManhMoi.VatChung;
        _maDiaDiem = manhMoi?.MaDiaDiem ?? 0;
        _maNhanVatNguon = manhMoi?.MaNhanVatNguon ?? 0;
        _laBatBuoc = manhMoi?.LaBatBuoc ?? false;
        DsDiaDiem = DsDiaDiemCuaVuAn(vuAn);
        // Nạn nhân không khai được manh mối nên không đưa vào danh sách; chỉ giữ khi manh mối đang sửa đã trỏ
        // tới nạn nhân, để không làm mất dữ liệu khi lưu.
        DsNhanVat = DsLuaChon(vuAn.NhanVats
            .Where(n => !n.LaNanNhan || n.MaNhanVat == _maNhanVatNguon)
            .Select(n => new QuanLyVuAnLuaChon(n.MaNhanVat, n.LaNanNhan ? $"{n.HoTen} (nạn nhân)" : n.HoTen)),
            "(Không có)");
    }

    public override string TieuDeForm => LaMoi ? "Manh mối mới" : "Manh mối";
    public override string CauHoiXoa => $"Xóa manh mối \"{_tenCu}\"?\nThao tác không thể hoàn tác.";

    public List<QuanLyVuAnLuaChonMa> DsLoai { get; } =
        LoaiManhMoi.TatCa.Select(l => new QuanLyVuAnLuaChonMa(l, MaSangChuConverter.Doi(l))).ToList();

    public List<QuanLyVuAnLuaChon> DsDiaDiem { get; }
    public List<QuanLyVuAnLuaChon> DsNhanVat { get; }

    [ObservableProperty] private string _tenManhMoi;
    [ObservableProperty] private string _moTa;
    [ObservableProperty] private string _loai;
    [ObservableProperty] private int _maDiaDiem;
    [ObservableProperty] private int _maNhanVatNguon;
    [ObservableProperty] private bool _laBatBuoc;

    public override async Task<string> LuuAsync(CaseService dichVu)
    {
        var dto = new ManhMoiDTO
        {
            MaManhMoi = _maManhMoi,
            MaVuAn = _maVuAn,
            TenManhMoi = TenManhMoi,
            MoTa = MoTa,
            Loai = Loai,
            MaDiaDiem = MaHoacNull(MaDiaDiem),
            MaNhanVatNguon = MaHoacNull(MaNhanVatNguon),
            LaBatBuoc = LaBatBuoc,
        };
        if (LaMoi) return $"mm:{(await dichVu.ThemManhMoiAsync(dto)).MaManhMoi}";
        await dichVu.CapNhatManhMoiAsync(dto);
        return $"mm:{_maManhMoi}";
    }

    public override Task XoaAsync(CaseService dichVu) => dichVu.XoaManhMoiAsync(_maManhMoi);
}

public sealed partial class QuanLyVuAnFormSuKien : QuanLyVuAnForm
{
    private readonly int _maSuKien;
    private readonly int _maVuAn;

    public QuanLyVuAnFormSuKien(VuAnDTO vuAn, SuKienDTO? suKien)
    {
        LaMoi = suKien is null;
        _maVuAn = vuAn.MaVuAn;
        _maSuKien = suKien?.MaSuKien ?? 0;
        _thoiDiem = suKien?.ThoiDiem.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "";
        _moTa = suKien?.MoTa ?? "";
        _maNhanVat = suKien?.MaNhanVat ?? 0;
        _maDiaDiem = suKien?.MaDiaDiem ?? 0;
        _laSuThat = suKien?.LaSuThat ?? true;
        DsNhanVat = DsNhanVatCuaVuAn(vuAn);
        DsDiaDiem = DsDiaDiemCuaVuAn(vuAn);
    }

    public override string TieuDeForm => LaMoi ? "Sự kiện mới" : "Sự kiện trong dòng thời gian";
    public override string CauHoiXoa => "Xóa sự kiện này khỏi dòng thời gian?\nThao tác không thể hoàn tác.";

    public List<QuanLyVuAnLuaChon> DsNhanVat { get; }
    public List<QuanLyVuAnLuaChon> DsDiaDiem { get; }

    [ObservableProperty] private string _thoiDiem;
    [ObservableProperty] private string _moTa;
    [ObservableProperty] private int _maNhanVat;
    [ObservableProperty] private int _maDiaDiem;
    [ObservableProperty] private bool _laSuThat;

    public override async Task<string> LuuAsync(CaseService dichVu)
    {
        if (!CaseValidator.ThuDocThoiDiem(ThoiDiem, out var gio))
            throw new NghiepVuException("Thời điểm phải có dạng HH:mm, ví dụ 21:15.");

        var dto = new SuKienDTO
        {
            MaSuKien = _maSuKien,
            MaVuAn = _maVuAn,
            ThoiDiem = gio,
            MoTa = MoTa,
            MaNhanVat = MaHoacNull(MaNhanVat),
            MaDiaDiem = MaHoacNull(MaDiaDiem),
            LaSuThat = LaSuThat,
        };
        if (LaMoi) return $"sk:{(await dichVu.ThemSuKienAsync(dto)).MaSuKien}";
        await dichVu.CapNhatSuKienAsync(dto);
        return $"sk:{_maSuKien}";
    }

    public override Task XoaAsync(CaseService dichVu) => dichVu.XoaSuKienAsync(_maSuKien);
}

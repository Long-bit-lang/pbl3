using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Converters;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>
/// Quản lý vụ án của Biên kịch (UC13–UC15): danh sách vụ án – cây nội dung – form chi tiết,
/// kiểm tra nhất quán, đổi trạng thái, chơi thử, xóa. Tham số mở màn hình: int? mã vụ án.
/// </summary>
public partial class QuanLyVuAnViewModel : ViewModelBase
{
    private readonly CaseService _caseService;
    private readonly GameService _game;
    private readonly IDieuHuong _dieuHuong;
    private readonly IHopThoai _hopThoai;

    private QuanLyVuAnNut? _nutDangChon;
    private bool _dangDongBo;   // đang tự đổi lựa chọn trong danh sách: không coi là người dùng chọn
    private int _lanTai;        // bỏ kết quả tải cũ khi đã chọn vụ án khác

    public QuanLyVuAnViewModel(CaseService caseService, GameService game, IDieuHuong dieuHuong, IHopThoai hopThoai)
    {
        _caseService = caseService;
        _game = game;
        _dieuHuong = dieuHuong;
        _hopThoai = hopThoai;
    }

    public override string TieuDe => "Quản lý vụ án";

    public ObservableCollection<VuAnDTO> DsVuAn { get; } = new();
    public ObservableCollection<QuanLyVuAnNut> DsNut { get; } = new();

    public List<QuanLyVuAnLuaChonMa> DsTrangThai { get; } =
        TrangThaiVuAn.TatCa.Select(t => new QuanLyVuAnLuaChonMa(t, MaSangChuConverter.Doi(t))).ToList();

    [ObservableProperty]
    private VuAnDTO? _vuAnDangChon;

    /// <summary>Toàn bộ nội dung vụ án đang mở (null: chưa mở vụ án nào).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(KiemTraCommand), nameof(DoiTrangThaiCommand),
        nameof(ChoiThuCommand), nameof(XoaVuAnCommand))]
    [NotifyPropertyChangedFor(nameof(DangXuatBan))]
    private VuAnDTO? _chiTiet;

    [ObservableProperty]
    private QuanLyVuAnForm? _formHienTai;

    [ObservableProperty]
    private KetQuaKiemTraDTO? _ketQuaKiemTra;

    [ObservableProperty]
    private string _trangThaiMoi = TrangThaiVuAn.Nhap;

    [ObservableProperty]
    private bool _chuaCoVuAn;

    /// <summary>Lần lưu vừa rồi bị từ chối: nội dung đang gõ trong form chưa có trong CSDL.</summary>
    [ObservableProperty]
    private bool _chuaLuuDuoc;

    public bool DangXuatBan => ChiTiet?.TrangThai == TrangThaiVuAn.XuatBan;

    private bool CoVuAn => ChiTiet is not null;

    public override Task KhiMoAsync(object? thamSo) => ChayAsync(async () =>
    {
        await TaiDanhSachAsync();
        if (thamSo is int ma) await MoVuAnAsync(ma, "tt");
    });

    public override bool CoTheRoi() => ChoPhepBoThayDoi();

    // =====================================================================
    // Danh sách vụ án
    // =====================================================================

    private async Task TaiDanhSachAsync()
    {
        var ds = await _caseService.LayVuAnCuaToiAsync();
        _dangDongBo = true;
        DsVuAn.Clear();
        foreach (var v in ds) DsVuAn.Add(v);
        VuAnDangChon = DsVuAn.FirstOrDefault(v => v.MaVuAn == ChiTiet?.MaVuAn);
        _dangDongBo = false;
        ChuaCoVuAn = DsVuAn.Count == 0;
    }

    partial void OnVuAnDangChonChanged(VuAnDTO? oldValue, VuAnDTO? newValue)
    {
        if (!_dangDongBo && newValue is not null) _ = ChonVuAnAsync(oldValue, newValue);
    }

    private async Task ChonVuAnAsync(VuAnDTO? cu, VuAnDTO moi)
    {
        await Task.Yield();   // để ListBox cập nhật xong rồi mới hỏi / trả lại lựa chọn cũ
        if (!ReferenceEquals(VuAnDangChon, moi) || moi.MaVuAn == ChiTiet?.MaVuAn) return;
        if (!ChoPhepBoThayDoi())
        {
            _dangDongBo = true;
            VuAnDangChon = cu;
            _dangDongBo = false;
            return;
        }
        await ChayAsync(() => MoVuAnAsync(moi.MaVuAn, "tt"));
    }

    private async Task MoVuAnAsync(int maVuAn, string khoaNut)
    {
        var lan = ++_lanTai;
        var vuAn = await _caseService.LayChiTietAsync(maVuAn);
        if (lan != _lanTai) return;

        ChiTiet = vuAn;
        TrangThaiMoi = vuAn.TrangThai;
        KetQuaKiemTra = null;
        CapNhatDongTrongDanhSach(vuAn);
        DungCay(khoaNut);
    }

    /// <summary>Thay dòng tương ứng trong danh sách để tên/trạng thái hiển thị đúng.</summary>
    private void CapNhatDongTrongDanhSach(VuAnDTO vuAn)
    {
        _dangDongBo = true;
        for (var i = 0; i < DsVuAn.Count; i++)
        {
            if (DsVuAn[i].MaVuAn != vuAn.MaVuAn) continue;
            DsVuAn[i] = vuAn;
            VuAnDangChon = vuAn;
            break;
        }
        _dangDongBo = false;
    }

    private void DongVuAn()
    {
        _lanTai++;
        _dangDongBo = true;
        VuAnDangChon = null;
        _dangDongBo = false;
        ChiTiet = null;
        KetQuaKiemTra = null;
        _nutDangChon = null;
        DsNut.Clear();
        FormHienTai = null;
    }

    [RelayCommand]
    private void TaoVuAn()
    {
        if (!ChoPhepBoThayDoi()) return;
        ThongBaoLoi = null;
        ThongBao = null;
        DongVuAn();
        DatForm(new QuanLyVuAnFormThongTin(null));
    }

    // =====================================================================
    // Cây nội dung
    // =====================================================================

    private IEnumerable<QuanLyVuAnNut> TatCaNut() => DsNut.SelectMany(n => n.VaConChau());

    /// <param name="giuForm">Chỉ dựng lại cây, giữ nguyên form đang mở (cùng nội dung đang gõ).</param>
    private void DungCay(string khoaChon, bool giuForm = false)
    {
        if (ChiTiet is not { } v) return;
        var lanDau = DsNut.Count == 0;
        var moRong = TatCaNut().Where(n => n.MoRong).Select(n => n.Khoa).ToHashSet();

        _nutDangChon = null;
        if (!giuForm) FormHienTai = null;
        DsNut.Clear();

        DsNut.Add(new QuanLyVuAnNut("tt", "Thông tin chung", () => new QuanLyVuAnFormThongTin(v)));

        // Địa điểm
        var themDiaDiem = new QuanLyVuAnThem("+ Thêm địa điểm", QuanLyVuAnLoaiMuc.DiaDiem);
        var nhomDiaDiem = new QuanLyVuAnNut("g:dd", $"Địa điểm ({v.DiaDiems.Count})", () => new QuanLyVuAnFormNhom(
            "Địa điểm", "Những nơi người chơi khám phá để tìm manh mối.", v.DiaDiems.Count, themDiaDiem));
        foreach (var d in v.DiaDiems)
            nhomDiaDiem.Them(new QuanLyVuAnNut($"dd:{d.MaDiaDiem}", d.TenDiaDiem,
                () => CoNutThem(new QuanLyVuAnFormDiaDiem(v.MaVuAn, d), themDiaDiem)));
        DsNut.Add(nhomDiaDiem);

        // Nhân vật ⇒ bí mật, ký ức
        var themNhanVat = new QuanLyVuAnThem("+ Thêm nhân vật", QuanLyVuAnLoaiMuc.NhanVat);
        var nhomNhanVat = new QuanLyVuAnNut("g:nv", $"Nhân vật ({v.NhanVats.Count})", () => new QuanLyVuAnFormNhom(
            "Nhân vật", "Nạn nhân và các nghi phạm. Cần đúng một nạn nhân; hung thủ chọn ở \"Thông tin chung\".",
            v.NhanVats.Count, themNhanVat));
        foreach (var nv in v.NhanVats)
        {
            var laHungThu = v.MaHungThu == nv.MaNhanVat;
            var themBiMat = new QuanLyVuAnThem("+ Thêm bí mật", QuanLyVuAnLoaiMuc.BiMat, nv.MaNhanVat);
            var themKyUc = new QuanLyVuAnThem("+ Thêm ký ức", QuanLyVuAnLoaiMuc.KyUc, nv.MaNhanVat);
            var nutNv = nhomNhanVat.Them(new QuanLyVuAnNut($"nv:{nv.MaNhanVat}", nv.HoTen,
                () => CoNutThem(new QuanLyVuAnFormNhanVat(v.MaVuAn, nv, laHungThu), themBiMat, themKyUc, themNhanVat),
                laHungThu ? "hung thủ" : nv.LaNanNhan ? "nạn nhân" : ""));

            var nhomBiMat = nutNv.Them(new QuanLyVuAnNut($"g:bm:{nv.MaNhanVat}", $"Bí mật ({nv.BiMats.Count})",
                () => new QuanLyVuAnFormNhom($"Bí mật của {nv.HoTen}",
                    "Điều nhân vật giấu kín. Bí mật mức 3 bắt buộc có manh mối mở khóa.", nv.BiMats.Count, themBiMat)));
            foreach (var bm in nv.BiMats)
                nhomBiMat.Them(new QuanLyVuAnNut($"bm:{bm.MaBiMat}", RutGon(bm.NoiDung),
                    () => CoNutThem(new QuanLyVuAnFormBiMat(v, nv.MaNhanVat, bm), themBiMat), $"mức {bm.MucDo}"));

            var nhomKyUc = nutNv.Them(new QuanLyVuAnNut($"g:ku:{nv.MaNhanVat}", $"Ký ức ({nv.KyUcs.Count})",
                () => new QuanLyVuAnFormNhom($"Ký ức của {nv.HoTen}",
                    "Điều nhân vật biết hoặc khai. Hung thủ cần ít nhất một lời khai giả nhắc tới thời gian.",
                    nv.KyUcs.Count, themKyUc)));
            foreach (var ku in nv.KyUcs)
                nhomKyUc.Them(new QuanLyVuAnNut($"ku:{ku.MaKyUc}", ku.ChuDe,
                    () => CoNutThem(new QuanLyVuAnFormKyUc(v, nv.MaNhanVat, ku), themKyUc),
                    ku.LaSuThat ? "" : "khai giả"));
        }
        DsNut.Add(nhomNhanVat);

        // Manh mối
        var themManhMoi = new QuanLyVuAnThem("+ Thêm manh mối", QuanLyVuAnLoaiMuc.ManhMoi);
        var nhomManhMoi = new QuanLyVuAnNut("g:mm", $"Manh mối ({v.ManhMois.Count})", () => new QuanLyVuAnFormNhom(
            "Manh mối", "Vật chứng, tài liệu, lời khai. Cần ít nhất 2 manh mối bắt buộc.", v.ManhMois.Count, themManhMoi));
        foreach (var m in v.ManhMois)
            nhomManhMoi.Them(new QuanLyVuAnNut($"mm:{m.MaManhMoi}", m.TenManhMoi,
                () => CoNutThem(new QuanLyVuAnFormManhMoi(v, m), themManhMoi), m.LaBatBuoc ? "bắt buộc" : ""));
        DsNut.Add(nhomManhMoi);

        // Dòng thời gian
        var themSuKien = new QuanLyVuAnThem("+ Thêm sự kiện", QuanLyVuAnLoaiMuc.SuKien);
        var nhomSuKien = new QuanLyVuAnNut("g:sk", $"Dòng thời gian ({v.DongThoiGians.Count})", () => new QuanLyVuAnFormNhom(
            "Dòng thời gian", "Diễn biến thật và theo lời khai. Một người không thể ở hai nơi cùng lúc.",
            v.DongThoiGians.Count, themSuKien));
        foreach (var s in v.DongThoiGians)
            nhomSuKien.Them(new QuanLyVuAnNut($"sk:{s.MaSuKien}", $"{s.ThoiDiem:HH\\:mm}  {RutGon(s.MoTa)}",
                () => CoNutThem(new QuanLyVuAnFormSuKien(v, s), themSuKien), s.LaSuThat ? "" : "theo lời khai"));
        DsNut.Add(nhomSuKien);

        foreach (var nut in TatCaNut())
            nut.MoRong = moRong.Contains(nut.Khoa) || (lanDau && nut.Cha is null);

        var chon = TatCaNut().FirstOrDefault(n => n.Khoa == khoaChon) ?? DsNut[0];
        for (var cha = chon.Cha; cha is not null; cha = cha.Cha) cha.MoRong = true;
        if (giuForm)
        {
            _nutDangChon = chon;
            chon.DuocChon = true;
        }
        else
        {
            MoNut(chon);
        }
    }

    private static QuanLyVuAnForm CoNutThem(QuanLyVuAnForm form, params QuanLyVuAnThem[] them)
    {
        form.DsThem.AddRange(them);
        return form;
    }

    private static string RutGon(string s)
    {
        var mot = s.ReplaceLineEndings(" ");
        return mot.Length <= 40 ? mot : mot[..39] + "…";
    }

    private void MoNut(QuanLyVuAnNut nut)
    {
        _nutDangChon = nut;
        nut.DuocChon = true;
        DatForm(nut.TaoForm());
    }

    private void DatForm(QuanLyVuAnForm form)
    {
        ChuaLuuDuoc = false;
        FormHienTai = null;   // dựng lại giao diện để ComboBox cũ không ghi ngược vào form mới
        form.BatDauTheoDoi();
        FormHienTai = form;
    }

    /// <summary>Code-behind gọi khi người dùng chọn một nút trên cây.</summary>
    public void ChonNut(QuanLyVuAnNut nut)
    {
        if (ReferenceEquals(nut, _nutDangChon) || !TatCaNut().Contains(nut)) return;
        if (!ChoPhepBoThayDoi())
        {
            if (_nutDangChon is { } cu)
            {
                nut.DuocChon = false;
                cu.DuocChon = false;
                cu.DuocChon = true;
            }
            return;
        }
        MoNut(nut);
    }

    private bool ChoPhepBoThayDoi()
        => FormHienTai is not { DaSua: true }
           || _hopThoai.XacNhan("Mục đang mở có thay đổi chưa lưu. Bỏ các thay đổi đó?", "Chưa lưu");

    // =====================================================================
    // Form chi tiết
    // =====================================================================

    [RelayCommand]
    private void Them(QuanLyVuAnThem them)
    {
        if (ChiTiet is not { } v || !ChoPhepBoThayDoi()) return;
        DatForm(them.Loai switch
        {
            QuanLyVuAnLoaiMuc.DiaDiem => new QuanLyVuAnFormDiaDiem(v.MaVuAn, null),
            QuanLyVuAnLoaiMuc.NhanVat => new QuanLyVuAnFormNhanVat(v.MaVuAn, null),
            QuanLyVuAnLoaiMuc.BiMat => new QuanLyVuAnFormBiMat(v, them.MaNhanVat, null),
            QuanLyVuAnLoaiMuc.KyUc => new QuanLyVuAnFormKyUc(v, them.MaNhanVat, null),
            QuanLyVuAnLoaiMuc.ManhMoi => new QuanLyVuAnFormManhMoi(v, null),
            _ => new QuanLyVuAnFormSuKien(v, null),
        });
    }

    [RelayCommand]
    private async Task LuuAsync()
    {
        if (FormHienTai is not { CoTheLuu: true } form) return;
        ChuaLuuDuoc = false;
        await ChayAsync(async () =>
        {
            string khoa;
            try
            {
                khoa = await form.LuuAsync(_caseService);
            }
            catch (NghiepVuException)
            {
                ChuaLuuDuoc = form.DaSua;
                await TaiLaiGiuFormAsync();
                throw;
            }
            form.DaSua = false;
            FormHienTai = null;   // đã ghi xong: không cho bấm "Lưu" lần nữa trên form cũ
            if (form is QuanLyVuAnFormThongTin { LaMoi: true } moi)
            {
                await TaiDanhSachAsync();
                await MoVuAnAsync(moi.MaVuAn, khoa);
            }
            else if (ChiTiet is { } v)
            {
                await MoVuAnAsync(v.MaVuAn, khoa);
            }
        }, "Đã lưu.");
    }

    /// <summary>Bỏ thay đổi chưa lưu (hoặc bỏ mục đang thêm).</summary>
    [RelayCommand]
    private void HoanTac()
    {
        if (_nutDangChon is { } nut) DatForm(nut.TaoForm());
        else FormHienTai = null;   // đang tạo vụ án mới
    }

    [RelayCommand]
    private async Task XoaMucAsync()
    {
        if (FormHienTai is not { CoTheXoa: true } form || ChiTiet is not { } v) return;
        if (!_hopThoai.XacNhan(form.CauHoiXoa, "Xác nhận xóa")) return;
        var khoaCha = _nutDangChon?.Cha?.Khoa ?? "tt";
        await ChayAsync(async () =>
        {
            try
            {
                await form.XoaAsync(_caseService);
            }
            catch (NghiepVuException)
            {
                await TaiLaiGiuFormAsync();
                throw;
            }
            form.DaSua = false;
            FormHienTai = null;
            await MoVuAnAsync(v.MaVuAn, khoaCha);
        }, "Đã xóa.");
    }

    /// <summary>
    /// Lưu/xóa bị từ chối thì CSDL giữ nguyên (đã hoàn tác): tải lại để trạng thái và cây khớp CSDL, nhưng giữ
    /// form đang mở để không mất nội dung đang gõ ("Hủy thay đổi" lấy lại dữ liệu đã lưu).
    /// </summary>
    private async Task TaiLaiGiuFormAsync()
    {
        if (ChiTiet is not { } cu) return;   // đang tạo vụ án mới
        try
        {
            var vuAn = await _caseService.LayChiTietAsync(cu.MaVuAn);
            if (ChiTiet?.MaVuAn != cu.MaVuAn) return;
            ChiTiet = vuAn;
            if (vuAn.TrangThai != cu.TrangThai) TrangThaiMoi = vuAn.TrangThai;
            CapNhatDongTrongDanhSach(vuAn);
            DungCay(_nutDangChon?.Khoa ?? "tt", giuForm: true);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);   // giữ thông báo lỗi gốc của thao tác
        }
    }

    // =====================================================================
    // Thanh công cụ
    // =====================================================================

    [RelayCommand(CanExecute = nameof(CoVuAn))]
    private async Task KiemTraAsync()
    {
        if (ChiTiet is not { } v) return;
        await ChayAsync(async () => KetQuaKiemTra = await _caseService.KiemTraAsync(v.MaVuAn));
    }

    [RelayCommand]
    private void DongKiemTra() => KetQuaKiemTra = null;

    [RelayCommand(CanExecute = nameof(CoVuAn))]
    private async Task DoiTrangThaiAsync()
    {
        if (ChiTiet is not { } v) return;
        var moi = TrangThaiMoi;
        if (moi == v.TrangThai)
        {
            ThongBao = "Vụ án đang ở trạng thái này rồi.";
            return;
        }

        if (moi == TrangThaiVuAn.XuatBan)
        {
            var hopLe = false;
            await ChayAsync(async () =>
            {
                var kq = await _caseService.KiemTraAsync(v.MaVuAn);
                KetQuaKiemTra = kq;
                if (!kq.HopLe)
                    throw new NghiepVuException("Vụ án còn lỗi nên chưa thể xuất bản – xem danh sách lỗi bên dưới.");
                hopLe = true;
            });
            if (!hopLe || !_hopThoai.XacNhan(
                    $"Xuất bản vụ án \"{v.TenVuAn}\" để người chơi thấy ở sảnh?", "Xuất bản vụ án"))
                return;
        }

        await ChayAsync(async () =>
        {
            await _caseService.DoiTrangThaiAsync(v.MaVuAn, moi);
            var moiNhat = await _caseService.LayChiTietAsync(v.MaVuAn);
            if (ChiTiet?.MaVuAn != v.MaVuAn) return;
            // Nội dung không đổi nên giữ nguyên cây và form đang sửa.
            ChiTiet = moiNhat;
            CapNhatDongTrongDanhSach(moiNhat);
        }, $"Đã chuyển vụ án sang trạng thái \"{MaSangChuConverter.Doi(moi)}\".");
    }

    [RelayCommand(CanExecute = nameof(CoVuAn))]
    private async Task ChoiThuAsync()
    {
        if (ChiTiet is not { } v || !ChoPhepBoThayDoi()) return;

        KetQuaKiemTraDTO? kq = null;
        var daChoi = false;
        if (!await ChayAsync(async () =>
            {
                kq = await _caseService.KiemTraAsync(v.MaVuAn);
                daChoi = (await _game.LayLichSuAsync()).Any(l => l.MaVuAn == v.MaVuAn);
            }) || kq is null)
            return;

        var canhBao = new List<string>();
        if (!kq.HopLe)
        {
            KetQuaKiemTra = kq;
            canhBao.Add($"Vụ án còn {kq.Loi.Count} lỗi nhất quán nên có thể không chơi trọn vẹn được.");
        }
        if (!daChoi)
            canhBao.Add("Chơi thử tạo một lượt chơi của riêng bạn: lượt này không tính vào bảng xếp hạng, " +
                        "và được xóa cùng nếu sau này bạn xóa vụ án hoặc một nhân vật của vụ án.");
        if (canhBao.Count > 0
            && !_hopThoai.XacNhan(string.Join("\n\n", canhBao) + "\n\nTiếp tục chơi thử?", "Chơi thử"))
            return;

        await ChayAsync(async () =>
        {
            var luot = await _game.BatDauHoacTiepTucAsync(v.MaVuAn);
            _dieuHuong.CapNhatThamSo((int?)v.MaVuAn);   // "Quay lại" mở đúng vụ án đang chơi thử
            await _dieuHuong.DiToiAsync<HienTruongViewModel>(luot.MaLuotChoi);
        });
    }

    [RelayCommand(CanExecute = nameof(CoVuAn))]
    private async Task XoaVuAnAsync()
    {
        if (ChiTiet is not { } v) return;
        if (!_hopThoai.XacNhan(
                $"Xóa vụ án \"{v.TenVuAn}\" cùng toàn bộ nhân vật, manh mối, dòng thời gian và các lượt chơi thử " +
                "của bạn?\nThao tác không thể hoàn tác.",
                "Xóa vụ án"))
            return;
        await ChayAsync(async () =>
        {
            await _caseService.XoaVuAnAsync(v.MaVuAn);
            DongVuAn();
            await TaiDanhSachAsync();
        }, "Đã xóa vụ án.");
    }
}

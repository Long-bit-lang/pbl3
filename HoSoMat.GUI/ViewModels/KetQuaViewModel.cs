using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;
using HoSoMat.GUI.Services;

namespace HoSoMat.GUI.ViewModels;

/// <summary>Kết quả vụ án (UC10): đúng/sai, chi tiết điểm, nhận xét, lời thú tội, dòng thời gian thật.</summary>
public partial class KetQuaViewModel : ViewModelBase
{
    private readonly GameService _game;
    private readonly IDieuHuong _dieuHuong;

    public KetQuaViewModel(GameService game, IDieuHuong dieuHuong)
    {
        _game = game;
        _dieuHuong = dieuHuong;
    }

    public override string TieuDe => "Kết quả vụ án";

    public ObservableCollection<KetQuaDongDiem> DsChiTietDiem { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieuDeKetQua), nameof(NhanXet))]
    private KetQuaVuAnDTO? _ketQua;

    [ObservableProperty] private string? _ghiChuDiem;
    [ObservableProperty] private bool _khongCoDongThoiGian;

    public string TieuDeKetQua => KetQua?.DungHungThu == true ? "PHÁ ÁN THÀNH CÔNG" : "PHÁ ÁN THẤT BẠI";

    public string NhanXet => KetQua?.NhanXetAI
        ?? "Thẩm phán AI không khả dụng lúc chấm: điểm lập luận được tính theo số manh mối quan trọng mà bạn nhắc tới.";

    public override Task KhiMoAsync(object? thamSo)
    {
        if (thamSo is not int ma)
        {
            ThongBaoLoi = "Thiếu mã lượt chơi.";
            return Task.CompletedTask;
        }

        return ChayAsync(async () =>
        {
            var ketQua = await _game.LayKetQuaAsync(ma);
            TinhChiTiet(ketQua);
            KhongCoDongThoiGian = ketQua.DongThoiGianThat.Count == 0;
            KetQua = ketQua;
        });
    }

    /// <summary>Diễn giải công thức điểm (CongThucDiem) theo số liệu của lượt chơi.</summary>
    private void TinhChiTiet(KetQuaVuAnDTO kq)
    {
        var hungThu = kq.DungHungThu ? LuatChoi.DiemDungHungThu : 0;
        var manhMoi = kq.DuManhMoi ? LuatChoi.DiemDuManhMoi : 0;
        var lapLuan = LuatChoi.HeSoDiemLapLuan * kq.DiemLapLuan;
        var phatGoiY = LuatChoi.PhatMoiGoiY * kq.SoGoiYDaDung;
        var truocPhatThoiGian = hungThu + manhMoi + lapLuan - phatGoiY;
        var phatThoiGian = (int)Math.Min(LuatChoi.PhatThoiGianToiDa,
            LuatChoi.PhatMoiPhut * Math.Floor(Math.Max(0, kq.SoPhutChoi - LuatChoi.SoPhutKhongPhat)));

        // SoPhutChoi đã làm tròn 1 chữ số nên số phút vượt có thể lệch 1 so với lúc chấm: theo điểm đã lưu.
        var phatThucTe = truocPhatThoiGian - kq.Diem;
        if (kq.Diem > 0 && phatThucTe >= 0 && phatThucTe <= LuatChoi.PhatThoiGianToiDa
            && Math.Abs(phatThucTe - phatThoiGian) <= LuatChoi.PhatMoiPhut)
            phatThoiGian = phatThucTe;

        DsChiTietDiem.Clear();
        DsChiTietDiem.Add(new("Đúng hung thủ", $"+{hungThu}", false));
        DsChiTietDiem.Add(new("Đủ manh mối quan trọng", $"+{manhMoi}", false));
        DsChiTietDiem.Add(new($"Lập luận ({kq.DiemLapLuan}/100 × {LuatChoi.HeSoDiemLapLuan})", $"+{lapLuan}", false));
        DsChiTietDiem.Add(new($"Phạt gợi ý ({kq.SoGoiYDaDung} lần)", $"−{phatGoiY}", phatGoiY > 0));
        DsChiTietDiem.Add(new(
            $"Phạt thời gian (quá {LuatChoi.SoPhutKhongPhat} phút, tối đa {LuatChoi.PhatThoiGianToiDa})",
            $"−{phatThoiGian}", phatThoiGian > 0));

        var tong = truocPhatThoiGian - phatThoiGian;
        GhiChuDiem = Math.Max(0, tong) != kq.Diem
            ? "Chi tiết được tính lại theo dữ liệu hiện tại của vụ án nên có thể lệch với điểm đã lưu."
            : tong < 0 ? "Điểm không xuống dưới 0." : null;
    }

    [RelayCommand]
    private Task VeSanhAsync()
    {
        _dieuHuong.XoaLichSu();
        return _dieuHuong.DiToiAsync<SanhVuAnViewModel>();
    }

    [RelayCommand]
    private Task XemLichSuAsync()
    {
        _dieuHuong.XoaLichSu();
        return _dieuHuong.DiToiAsync<LichSuViewModel>();
    }
}

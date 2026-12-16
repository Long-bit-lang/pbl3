using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DAL.Seed;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;

namespace HoSoMat.Tests.TangNghiepVu;

/// <summary>
/// Nhánh "yêu cầu song song đã đổi dòng trước" của các lệnh cập nhật có điều kiện. Trigger SQLite giả lập yêu cầu
/// song song: RAISE(IGNORE) bỏ qua lệnh UPDATE như thể điều kiện WHERE không còn khớp.
/// </summary>
public sealed class CapNhatCoDieuKienTests : IDisposable
{
    private const string LapLuan = "Tôi nghĩ người này là thủ phạm của vụ án mạng.";
    private readonly MoiTruongKiemThu _mt = new();

    public void Dispose() => _mt.Dispose();

    private DAL.Entities.LuotChoi DocLuot() => _mt.Csdl.Doc(db => db.LuotChois.Single());

    private void BoQuaCapNhat(string bang, string cot)
        => _mt.Csdl.ChayLenh($"CREATE TRIGGER bo_qua BEFORE UPDATE OF {cot} ON {bang} BEGIN SELECT RAISE(IGNORE); END");

    [Fact]
    public async Task GoiY_LuotVuaDoiOYeuCauKhac_KhongTruLuotKhongGoiAI()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        BoQuaCapNhat("LuotChoi", "SoGoiYDaDung");

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.YeuCauGoiYAsync(luot));

        Assert.Contains("vừa thay đổi", loi.Message);
        Assert.Empty(_mt.TroLy.CacCapDo);
        Assert.Equal(0, DocLuot().SoGoiYDaDung);
        Assert.Equal(0, _mt.Csdl.Doc(db => db.GoiYDaNhans.Count()));
    }

    [Fact]
    public async Task GoiY_SoanLoiSauKhiDaTruLuot_VanTraVaLuuGoiYChung()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        _mt.Csdl.ChayLenh("DROP TABLE CauHinhAI"); // đọc cấu hình agent lỗi, như CSDL chập chờn sau khi đã trừ lượt

        var goiY = await _mt.Game.YeuCauGoiYAsync(luot);

        Assert.Equal(GameService.GoiYChungKhiLoi, goiY.NoiDung);
        Assert.True(goiY.LaDuPhong);
        Assert.Equal(1, DocLuot().SoGoiYDaDung);
        Assert.Equal(GameService.GoiYChungKhiLoi, _mt.Csdl.Doc(db => db.GoiYDaNhans.Single().NoiDung));
    }

    [Fact]
    public async Task BoCuoc_LuotVuaKetThucOTheKhac_BaoLoiKhongGhiDe()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        BoQuaCapNhat("LuotChoi", "TrangThai");

        var loi = await Assert.ThrowsAsync<LuotChoiDaKetThucException>(() => _mt.Game.BoCuocAsync(luot));

        Assert.Equal(GameService.LuotVuaKetThuc, loi.Message);
        Assert.Equal(TrangThaiLuotChoi.DangChoi, DocLuot().TrangThai);
    }

    [Fact]
    public async Task KetLuan_LuotVuaKetThucLucLuuDiem_HoanTacCaGiaoDich()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        _mt.Csdl.ThemManhMoiDaThu(luot, _mt.Ma.M1, _mt.Ma.M2, _mt.Ma.M3);
        // Ngay khi điểm được ghi, một thẻ khác bỏ cuộc lượt này (trigger chạy trong cùng giao dịch lưu điểm).
        _mt.Csdl.ChayLenh("CREATE TRIGGER bo_cuoc AFTER UPDATE OF DiemLapLuan ON KetLuan BEGIN " +
                          $"UPDATE LuotChoi SET TrangThai = '{TrangThaiLuotChoi.Bo}' WHERE MaLuotChoi = NEW.MaLuotChoi; END");

        var loi = await Assert.ThrowsAsync<LuotChoiDaKetThucException>(() => _mt.Game.KetLuanAsync(luot, _mt.Ma.Loc, LapLuan));

        Assert.Equal(GameService.LuotVuaKetThuc, loi.Message);
        Assert.Equal(TrangThaiLuotChoi.DangChoi, DocLuot().TrangThai);
        Assert.Null(_mt.Csdl.Doc(db => db.KetLuans.Single().DiemLapLuan));
    }

    [Fact]
    public async Task DangNhap_KhongGhiNhanDuocLanThu_TuChoiDuMatKhauDung()
    {
        // Một lần thử song song vừa khóa tài khoản giữa lúc đọc và lúc ghi nhận lần thử này.
        BoQuaCapNhat("TaiKhoan", "SoLanSaiMatKhau");

        var loi = await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Auth.DangNhapAsync(DuLieuMau.TenDangNhapNguoiChoi, DuLieuMau.MatKhauNguoiChoi));

        Assert.Contains("tạm khóa", loi.Message);
        Assert.False(_mt.Phien.DaDangNhap);
    }

    [Theory]
    [InlineData("Duyet")]
    [InlineData("TuChoi")]
    [InlineData("SuaJson")]
    public async Task BanNhap_VuaDuyetHoacTuChoiOTheKhac_BaoLoiKhongGhiDe(string thaoTac)
    {
        _mt.LaBienKich();
        var bn = await _mt.BanNhap.SinhBanNhapAsync(
            new YeuCauSinhVuAnDTO { BoiCanh = "Nhà máy ngoại ô", SoNghiPham = 4, DoKho = 3 });
        // Thẻ khác vừa duyệt hoặc từ chối bản nháp sau khi thao tác này đã đọc thấy ChoDuyet.
        BoQuaCapNhat("BanNhapVuAn", thaoTac == "SuaJson" ? "NoiDungJson" : "TrangThai");

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => thaoTac switch
        {
            "Duyet" => _mt.BanNhap.DuyetAsync(bn.MaBanNhap),
            "TuChoi" => _mt.BanNhap.TuChoiAsync(bn.MaBanNhap, "Trùng"),
            _ => _mt.BanNhap.CapNhatNoiDungAsync(bn.MaBanNhap, bn.NoiDungJson),
        });

        Assert.Equal(DraftService.BanNhapVuaDoi, loi.Message);
        // Duyệt: vụ án vừa tạo đã được hoàn tác; bản nháp không bị ghi gì.
        Assert.Equal((1, 5), _mt.Csdl.Doc(db => (db.VuAns.Count(), db.NhanVats.Count())));
        var banNhap = _mt.Csdl.Doc(db => db.BanNhapVuAns.Single());
        Assert.Equal((TrangThaiBanNhap.ChoDuyet, (int?)null, (int?)null, (string?)null),
            (banNhap.TrangThai, banNhap.MaVuAnTao, banNhap.MaNguoiDuyet, banNhap.GhiChuDuyet));
    }
}

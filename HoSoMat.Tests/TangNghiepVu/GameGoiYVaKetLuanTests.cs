using HoSoMat.BLL.Exceptions;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;

namespace HoSoMat.Tests.TangNghiepVu;

public sealed class GameGoiYVaKetLuanTests : IDisposable
{
    private const string LapLuanNgan = "Tôi nghĩ người này là thủ phạm của vụ án mạng.";
    private readonly MoiTruongKiemThu _mt = new();
    private MaMau Ma => _mt.Ma;

    public void Dispose() => _mt.Dispose();

    private async Task<int> BatDau(params int[] daThu)
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        _mt.Csdl.ThemManhMoiDaThu(luot, daThu);
        return luot;
    }

    private Task<int> BatDauDuManhMoi() => BatDau(Ma.M1, Ma.M2, Ma.M3);

    private DAL.Entities.LuotChoi DocLuot() => _mt.Csdl.Doc(db => db.LuotChois.Single());

    // ---------- Gợi ý ----------

    [Fact]
    public async Task TC14_GoiYLan4_BaoHetLuot_Lan3TangManhMoiConThieu()
    {
        var luot = await BatDau();

        var lan1 = await _mt.Game.YeuCauGoiYAsync(luot);
        var lan2 = await _mt.Game.YeuCauGoiYAsync(luot);
        var lan3 = await _mt.Game.YeuCauGoiYAsync(luot);
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.YeuCauGoiYAsync(luot));

        Assert.Equal(new[] { 2, 1, 0 }, new[] { lan1, lan2, lan3 }.Select(g => g.SoGoiYConLai));
        Assert.Equal(new[] { 1, 2, 3 }, _mt.TroLy.CacCapDo);
        Assert.Null(lan1.ManhMoiMoi);
        Assert.Null(lan2.ManhMoiMoi);
        // Một trong hai manh mối bắt buộc nằm ở hiện trường (M1, M2); không bao giờ là lời khai M3.
        Assert.Contains(lan3.ManhMoiMoi!.MaManhMoi, new[] { Ma.M1, Ma.M2 });
        Assert.Equal(NguonThuManhMoi.GoiY, lan3.ManhMoiMoi.NguonThu);
        Assert.Equal(3, DocLuot().SoGoiYDaDung);
        Assert.Equal("Gợi ý của AI giả.", lan3.NoiDung);
    }

    [Fact]
    public async Task GoiYCuoi_ChiConThieuManhMoiLoiKhai_KhongTang()
    {
        var luot = await BatDau(Ma.M1, Ma.M2);
        _mt.Csdl.Sua(db => db.LuotChois.Single().SoGoiYDaDung = 2);

        var goiY = await _mt.Game.YeuCauGoiYAsync(luot);

        Assert.Null(goiY.ManhMoiMoi);
        Assert.Equal(2, _mt.Csdl.Doc(db => db.ManhMoiDaThus.Count()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GoiY_AgentLoiHoacTat_GoiYDuPhongKhongLoDapAn(bool agentLoi)
    {
        var luot = await BatDau();
        if (agentLoi) _mt.TroLy.Loi = new TimeoutException();
        else _mt.TatAI(LoaiAgent.TroLy);
        var tenManhMoi = _mt.Csdl.Doc(db => db.ManhMois.Select(m => m.TenManhMoi).ToList());

        var cap1 = await _mt.Game.YeuCauGoiYAsync(luot);
        var cap2 = await _mt.Game.YeuCauGoiYAsync(luot);

        Assert.True(cap1.LaDuPhong);
        Assert.StartsWith("Bạn vẫn còn thiếu 3 manh mối quan trọng.", cap1.NoiDung);
        Assert.DoesNotContain("Phạm Văn Lộc", cap1.NoiDung);
        Assert.Contains("(1 lời khai, 1 tài liệu, 1 vật chứng)", cap2.NoiDung);
        Assert.DoesNotContain("hung thủ", cap2.NoiDung);
        Assert.All(tenManhMoi, ten => Assert.DoesNotContain(ten, cap2.NoiDung));
    }

    // ---------- Kết luận ----------

    [Fact]
    public async Task KetLuan_DieuKienKhongDat_BaoLoi_KhongLuu()
    {
        var luot = await BatDau();

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.KetLuanAsync(luot, Ma.Loc, LapLuanNgan));
        _mt.Csdl.ThemManhMoiDaThu(luot, Ma.M1);
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.KetLuanAsync(luot, Ma.Loc, new string('a', 29)));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.KetLuanAsync(luot, Ma.Loc, new string('a', 4001)));
        var nanNhan = await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Game.KetLuanAsync(luot, Ma.Khai, LapLuanNgan));

        Assert.Equal("Không thể buộc tội nạn nhân.", nanNhan.Message);
        Assert.Equal(0, _mt.Csdl.Doc(db => db.KetLuans.Count()));
        Assert.Equal(TrangThaiLuotChoi.DangChoi, DocLuot().TrangThai);
    }

    [Fact]
    public async Task TC15_ChonLocDuManhMoi_ThangDiemTu700()
    {
        var luot = await BatDauDuManhMoi();
        _mt.ThamPhan.KetQua = new DanhGiaDTO { DiemLapLuan = 0, NhanXet = "Sơ sài." };

        var kq = await _mt.Game.KetLuanAsync(luot, Ma.Loc, LapLuanNgan);

        Assert.Equal((TrangThaiLuotChoi.Thang, true, true, 700, 0, "Sơ sài."),
            (kq.TrangThai, kq.DungHungThu, kq.DuManhMoi, kq.Diem, kq.DiemLapLuan, kq.NhanXetAI));
        var trongCsdl = DocLuot();
        Assert.Equal((TrangThaiLuotChoi.Thang, (int?)700), (trongCsdl.TrangThai, trongCsdl.Diem));
        Assert.NotNull(trongCsdl.KetThuc);
        await Assert.ThrowsAsync<LuotChoiDaKetThucException>(() => _mt.Game.KetLuanAsync(luot, Ma.Loc, LapLuanNgan));
        await Assert.ThrowsAsync<LuotChoiDaKetThucException>(() => _mt.Game.ThamVanAsync(luot, Ma.Loc, "Hỏi", null));
    }

    [Fact]
    public async Task TC16_ChonQuan_ThuaVaXemSuThat()
    {
        var luot = await BatDauDuManhMoi();

        var kq = await _mt.Game.KetLuanAsync(luot, Ma.Quan, LapLuanNgan);
        var xemLai = await _mt.Game.LayKetQuaAsync(luot);

        Assert.Equal((TrangThaiLuotChoi.Thua, false, 440), (kq.TrangThai, kq.DungHungThu, kq.Diem));
        Assert.Equal(("Trần Minh Quân", "Phạm Văn Lộc"), (kq.TenNghiPhamBiBuocToi, kq.TenHungThu));
        Assert.StartsWith("Thưa ngài, chính tôi đã làm.", kq.LoiThuToi); // lời thú tội ngôi thứ nhất
        Assert.Contains("Động cơ:", kq.LoiThuToi);
        Assert.Equal(10, kq.DongThoiGianThat.Count);
        Assert.All(kq.DongThoiGianThat, s => Assert.True(s.LaSuThat));
        Assert.Equal((kq.Diem, kq.LoiThuToi, kq.DiemLapLuan), (xemLai.Diem, xemLai.LoiThuToi, xemLai.DiemLapLuan));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KetLuan_ThamPhanLoiHoacTat_DiemDuPhong_KhongCoNhanXet(bool agentLoi)
    {
        var luot = await BatDauDuManhMoi();
        if (agentLoi) _mt.ThamPhan.Loi = new InvalidOperationException("hỏng");
        else _mt.TatAI(LoaiAgent.ThamPhan);

        var kq = await _mt.Game.KetLuanAsync(luot, Ma.Loc,
            "Đáy tách trà còn cặn thuốc ngủ, chính Lộc đã mang lên.");

        Assert.Equal(33, kq.DiemLapLuan);   // chỉ nhắc tới 1/3 manh mối bắt buộc
        Assert.Null(kq.NhanXetAI);
        Assert.Equal(500 + 200 + 99, kq.Diem);
        Assert.Equal(agentLoi ? 1 : 0, _mt.ThamPhan.SoLanGoi);
    }

    [Fact]
    public async Task KetLuan_TruDiemGoiYVaThoiGian_DiemAIDuocKep()
    {
        var luot = await BatDau(Ma.M1);
        _mt.Csdl.Sua(db =>
        {
            var l = db.LuotChois.Single();
            l.BatDau = DateTime.Now.AddMinutes(-45.5);
            l.SoGoiYDaDung = 1;
        });
        _mt.ThamPhan.KetQua = new DanhGiaDTO { DiemLapLuan = 250, NhanXet = "  " };

        var kq = await _mt.Game.KetLuanAsync(luot, Ma.Loc, LapLuanNgan);

        Assert.False(kq.DuManhMoi);
        Assert.Equal((100, (string?)null), (kq.DiemLapLuan, kq.NhanXetAI));
        Assert.Equal(500 + 300 - 50 - 2 * 15, kq.Diem);
        Assert.Equal(1, kq.SoGoiYDaDung);
        Assert.InRange(kq.SoPhutChoi, 45.4, 46);
    }

    [Fact]
    public async Task KetLuan_LoiKhiGhiDiem_HoanTacCaHai_KetLuanLaiDuoc()
    {
        var luot = await BatDauDuManhMoi();
        _mt.Csdl.ChayLenh("CREATE TRIGGER chan BEFORE UPDATE ON LuotChoi BEGIN SELECT RAISE(ABORT, 'loi gia lap'); END");

        await Assert.ThrowsAnyAsync<Exception>(() => _mt.Game.KetLuanAsync(luot, Ma.Quan, LapLuanNgan));

        Assert.Equal(TrangThaiLuotChoi.DangChoi, DocLuot().TrangThai);
        Assert.Null(_mt.Csdl.Doc(db => db.KetLuans.Single()).DiemLapLuan);

        _mt.Csdl.ChayLenh("DROP TRIGGER chan");
        var kq = await _mt.Game.KetLuanAsync(luot, Ma.Loc, LapLuanNgan);

        Assert.True(kq.DungHungThu);
        Assert.Equal(Ma.Loc, _mt.Csdl.Doc(db => db.KetLuans.Single()).MaNhanVatBiBuocToi);
    }

    [Fact]
    public async Task KetLuan_BiKetLuanTuTheKhacGhiDeLucChoThamPhan_KhongChotLuot()
    {
        var luot = await BatDauDuManhMoi();
        // Thẻ khác nộp kết luận (buộc tội Quân) chen vào lúc thẩm phán đang chấm bản buộc tội Lộc.
        _mt.ThamPhan.KhiGoi = () => _mt.Csdl.Sua(db =>
        {
            var kl = db.KetLuans.Single();
            (kl.MaNhanVatBiBuocToi, kl.DungHungThu, kl.ThoiGian) = (Ma.Quan, false, kl.ThoiGian.AddSeconds(1));
        });

        var loi = await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.KetLuanAsync(luot, Ma.Loc, LapLuanNgan));

        Assert.Contains("kết luận nộp sau được dùng", loi.Message);
        Assert.Equal((TrangThaiLuotChoi.DangChoi, (int?)null), (DocLuot().TrangThai, DocLuot().Diem));
        var kl = _mt.Csdl.Doc(db => db.KetLuans.Single());
        Assert.Equal((Ma.Quan, (byte?)null), (kl.MaNhanVatBiBuocToi, kl.DiemLapLuan));
    }

    [Fact]
    public async Task KetQua_ManhMoiThuOTheKhacLucChoThamPhan_KhongTinhVaoDuManhMoi()
    {
        var luot = await BatDau(Ma.M1, Ma.M3);   // còn thiếu M2, tìm được ở hiện trường
        // Thẻ khác xem xét M2 khi thẩm phán đang chấm (lượt vẫn DangChoi): điểm đã tính theo sổ tay lúc nộp.
        _mt.ThamPhan.KhiGoi = () => _mt.Csdl.ThemManhMoiDaThu(luot, Ma.M2);

        var kq = await _mt.Game.KetLuanAsync(luot, Ma.Loc, LapLuanNgan);
        var xemLai = await _mt.Game.LayKetQuaAsync(luot);

        Assert.Equal(3, _mt.Csdl.Doc(db => db.ManhMoiDaThus.Count()));
        Assert.Equal((false, 500 + 3 * 80), (kq.DuManhMoi, kq.Diem));
        Assert.Equal((false, kq.Diem), (xemLai.DuManhMoi, xemLai.Diem));
    }

    [Fact]
    public async Task KetThuc_LuotDaKetThuc_KhongGhiDeKetQua()
    {
        var luot = await BatDauDuManhMoi();
        await _mt.Game.KetLuanAsync(luot, Ma.Loc, LapLuanNgan);

        await using var uow = _mt.Csdl.UowFactory.Tao();

        Assert.False(await uow.LuotChoi.KetThucAsync(luot, TrangThaiLuotChoi.Bo, DateTime.Now, null));
        Assert.Equal(TrangThaiLuotChoi.Thang, DocLuot().TrangThai);
        Assert.NotNull(DocLuot().Diem);
    }

    [Fact]
    public async Task LayKetQua_DangChoiHoacBoCuoc_BaoLoi()
    {
        var luot = await BatDau();

        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.LayKetQuaAsync(luot));
        await _mt.Game.BoCuocAsync(luot);
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.Game.LayKetQuaAsync(luot));
    }
}

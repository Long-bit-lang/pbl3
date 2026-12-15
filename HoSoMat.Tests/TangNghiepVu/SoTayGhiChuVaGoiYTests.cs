using HoSoMat.BLL.Exceptions;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;

namespace HoSoMat.Tests.TangNghiepVu;

/// <summary>Ghi chú riêng và gợi ý đã nhận được lưu trong CSDL (không còn ở máy người chơi).</summary>
public sealed class SoTayGhiChuVaGoiYTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();
    private MaMau Ma => _mt.Ma;

    public void Dispose() => _mt.Dispose();

    // ---------- Ghi chú ----------

    [Fact]
    public async Task GhiChu_LuuRoiDocLaiTrongSoTay_ChiKhoangTrangLaXoa()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        Assert.Equal("", (await _mt.Game.LaySoTayAsync(luot)).GhiChu);

        await _mt.Game.LuuGhiChuAsync(luot, "  Lộc nói dối giờ giấc.\nKiểm tra khay trà. ");
        Assert.Equal("  Lộc nói dối giờ giấc.\nKiểm tra khay trà. ", (await _mt.Game.LaySoTayAsync(luot)).GhiChu);

        await _mt.Game.LuuGhiChuAsync(luot, " \n\t ");
        Assert.Equal("", (await _mt.Game.LaySoTayAsync(luot)).GhiChu);
        Assert.Null(_mt.Csdl.Doc(db => db.LuotChois.Single().GhiChu));
    }

    [Fact]
    public async Task GhiChu_QuaDai_BaoLoiKhongLuu()
    {
        var luot = await _mt.BatDauVuAnMauAsync();

        await Assert.ThrowsAsync<NghiepVuException>(
            () => _mt.Game.LuuGhiChuAsync(luot, new string('a', LuatChoi.DoDaiGhiChuToiDa + 1)));
        await _mt.Game.LuuGhiChuAsync(luot, new string('a', LuatChoi.DoDaiGhiChuToiDa));

        Assert.Equal(LuatChoi.DoDaiGhiChuToiDa, _mt.Csdl.Doc(db => db.LuotChois.Single().GhiChu!.Length));
    }

    [Fact]
    public async Task GhiChu_LuotChoiDaKetThuc_VanLuuDuoc()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        await _mt.Game.BoCuocAsync(luot);

        await _mt.Game.LuuGhiChuAsync(luot, "Lần sau hỏi Trang trước.");

        Assert.Equal("Lần sau hỏi Trang trước.", (await _mt.Game.LaySoTayAsync(luot)).GhiChu);
    }

    [Fact]
    public async Task GhiChu_LuotChoiCuaNguoiKhac_KhongDuQuyen()
    {
        var luotCuaBienKich = _mt.Csdl.ThemLuotChoi(Ma.BienKich, Ma.VuAn);
        _mt.LaNguoiChoi();

        await Assert.ThrowsAsync<KhongDuQuyenException>(() => _mt.Game.LuuGhiChuAsync(luotCuaBienKich, "x"));
        Assert.Null(_mt.Csdl.Doc(db => db.LuotChois.Single(l => l.MaLuotChoi == luotCuaBienKich).GhiChu));
    }

    // ---------- Gợi ý đã nhận ----------

    [Fact]
    public async Task GoiY_LuuTheoCapDo_HienLaiTrongSoTay()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        var cap1 = await _mt.Game.YeuCauGoiYAsync(luot);
        _mt.TroLy.Loi = new TimeoutException();
        var cap2 = await _mt.Game.YeuCauGoiYAsync(luot);

        var goiYs = (await _mt.Game.LaySoTayAsync(luot)).GoiYs;

        Assert.Equal(new[] { 1, 2 }, goiYs.Select(g => g.CapDo));
        Assert.Equal(new[] { cap1.NoiDung, cap2.NoiDung }, goiYs.Select(g => g.NoiDung));
        Assert.Equal(new[] { false, true }, goiYs.Select(g => g.LaDuPhong));
    }

    [Fact]
    public async Task GoiY_NguoiChoiRoiTrangSauKhiDaTruLuot_GoiYVanDuocSoanVaLuu()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        using var huy = new CancellationTokenSource();
        _mt.TroLy.KhiGoi = huy.Cancel;

        var goiY = await _mt.Game.YeuCauGoiYAsync(luot, huy.Token);

        Assert.False(_mt.TroLy.TokenNhanDuoc.CanBeCanceled);
        Assert.Equal("Gợi ý của AI giả.", goiY.NoiDung);
        Assert.Equal(goiY.NoiDung, (await _mt.Game.LaySoTayAsync(luot)).GoiYs.Single().NoiDung);
    }

    [Fact]
    public async Task GoiY_HuyTruocKhiTruLuot_KhongTruLuot()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        using var huy = new CancellationTokenSource();
        huy.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _mt.Game.YeuCauGoiYAsync(luot, huy.Token));

        Assert.Equal(0, _mt.Csdl.Doc(db => db.LuotChois.Single().SoGoiYDaDung));
        Assert.Empty(_mt.TroLy.CacCapDo);
    }

    [Fact]
    public async Task TangSoGoiY_HaiYeuCauCungDocGiaTriCu_ChiMotYeuCauDuocTinh()
    {
        var luot = await _mt.BatDauVuAnMauAsync();
        // Yêu cầu từ thẻ trình duyệt khác chen vào giữa lúc đọc và lúc trừ lượt của yêu cầu này.
        await using (var uow = _mt.Csdl.UowFactory.Tao())
            Assert.True(await uow.LuotChoi.TangSoGoiYAsync(luot, 0));
        await using (var uow = _mt.Csdl.UowFactory.Tao())
            Assert.False(await uow.LuotChoi.TangSoGoiYAsync(luot, 0));

        Assert.Equal(1, _mt.Csdl.Doc(db => db.LuotChois.Single().SoGoiYDaDung));
    }

    [Fact]
    public async Task TangSoGoiY_LuotChoiDaKetThuc_KhongTang()
    {
        var luot = _mt.Csdl.ThemLuotChoi(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Thua);

        await using var uow = _mt.Csdl.UowFactory.Tao();

        Assert.False(await uow.LuotChoi.TangSoGoiYAsync(luot, 0));
        Assert.Equal(0, _mt.Csdl.Doc(db => db.LuotChois.Single().SoGoiYDaDung));
    }
}

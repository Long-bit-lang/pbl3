using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;

namespace HoSoMat.Tests.TangDuLieu;

public sealed class NhatKyVaBangXepHangTests : IDisposable
{
    private readonly CsdlKiemThu _csdl = CsdlKiemThu.CoDuLieuMau();
    private static MaMau Ma => CsdlKiemThu.Ma;

    public void Dispose() => _csdl.Dispose();

    private async Task<bool> ConLuot(string loai = LoaiAgent.TroLy)
    {
        await using var uow = _csdl.UowFactory.Tao();
        return await uow.AgentLog.ConLuotAsync(Ma.NguoiChoi, loai);
    }

    private void DatHanMuc(int soLuot)
        => _csdl.Sua(db => db.CauHinhAIs.Single(c => c.LoaiAgent == LoaiAgent.TroLy).SoLuotToiDaMoiNgay = soLuot);

    [Fact]
    public async Task ConLuot_ChiDemLuotGoiMoHinhTrongNgayCuaDungNguoiVaLoai()
    {
        DatHanMuc(2);
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.TroLy);
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.TroLy, 5, tenTool: "xem_so_tay");
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.TroLy, 5, thoiDiem: DateTime.Today.AddMinutes(-1));
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.NPC, 5);
        _csdl.ThemAgentLog(Ma.BienKich, LoaiAgent.TroLy, 5);

        Assert.True(await ConLuot());
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.TroLy, thoiDiem: DateTime.Today);
        Assert.False(await ConLuot());
    }

    [Fact]
    public async Task ConLuot_TatAIHoacHanMuc0HoacThieuCauHinh_TraVeFalse()
    {
        DatHanMuc(0);
        Assert.False(await ConLuot());

        DatHanMuc(10);
        _csdl.Sua(db => db.CauHinhAIs.Single(c => c.LoaiAgent == LoaiAgent.TroLy).BatAI = false);
        Assert.False(await ConLuot());

        Assert.False(await ConLuot("KhongCo"));
    }

    [Fact]
    public async Task NhatKy_TimKiem_LocTheoNgayLoaiLoiTuKhoaVaSoDong()
    {
        var homQua = DateTime.Today.AddDays(-1).AddHours(10);
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.NPC, thoiDiem: homQua, ketQua: "mat ket noi", coLoi: true);
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.NPC, tenTool: "tra_cuu_ky_uc");
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.TroLy, 3);
        await using var uow = _csdl.UowFactory.Tao();

        async Task<int> Dem(BoLocAgentLogDTO boLoc) => (await uow.AgentLog.TimKiemAsync(boLoc)).Count;

        Assert.Equal(5, await Dem(new() { SoDongToiDa = 0 }));
        Assert.Equal(2, await Dem(new() { LoaiAgent = " NPC " }));
        Assert.Equal(1, await Dem(new() { ChiLoi = true }));
        Assert.Equal(1, await Dem(new() { TuKhoa = "tra_cuu" }));
        Assert.Equal(1, await Dem(new() { TuKhoa = "mat ket" }));
        Assert.Equal(1, await Dem(new() { DenNgay = DateTime.Today.AddDays(-1) }));   // 00:00 = hết ngày
        Assert.Equal(4, await Dem(new() { TuNgay = DateTime.Today }));
        var haiDong = await uow.AgentLog.TimKiemAsync(new() { SoDongToiDa = 2 });
        Assert.Equal(2, haiDong.Count);
        Assert.True(haiDong[0].ThoiDiem >= haiDong[1].ThoiDiem);
    }

    [Fact]
    public async Task NhatKy_ThongKeTheoNgay_CongTokenLoiVaTiLe()
    {
        var homQua = DateTime.Today.AddDays(-1).AddHours(23);
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.NPC, thoiDiem: homQua);
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.NPC, 3, tokenVao: 100, tokenRa: 10);
        _csdl.ThemAgentLog(Ma.NguoiChoi, LoaiAgent.NPC, tenTool: "xem_bang_chung", coLoi: true);
        await using var uow = _csdl.UowFactory.Tao();

        var ketQua = await uow.AgentLog.ThongKeTheoNgayAsync(DateTime.Today.AddDays(-1), DateTime.Today);

        Assert.Equal(2, ketQua.Count);
        var homNay = ketQua[1];
        Assert.Equal((3, 1, 300L, 30L, 1), (homNay.SoLuotGoiMoHinh, homNay.SoLuotGoiTool, homNay.TongTokenVao,
            homNay.TongTokenRa, homNay.SoLoi));
        Assert.Equal(0.25, homNay.TiLeLoi);
    }

    [Fact]
    public async Task ViewBangXepHang_TinhTheoLuotKetThucDauTien_BoLuotTacGiaTuChoi()
    {
        var tacGiaKhac = _csdl.ThemTaiKhoan("bienkich2", VaiTroTen.BienKich);
        var vuAn2 = _csdl.ThemVuAn(tacGiaKhac, "Vụ án thứ hai");
        var t = new DateTime(2026, 12, 1, 8, 0, 0);
        void Luot(int ma, int vuAn, string trangThai, int? diem, int gio)
            => _csdl.ThemLuotChoi(ma, vuAn, trangThai, diem, ketThuc: trangThai == TrangThaiLuotChoi.DangChoi ? null : t.AddHours(gio));

        // Vụ mẫu: lượt kết luận đầu tiên theo KetThuc là lượt Thua 150 (dù được ghi sau lượt Thắng);
        // lượt bỏ cuộc kết thúc sớm hơn không được tính là lượt kết luận.
        Luot(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Bo, null, 0);
        Luot(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Thang, 900, 5);
        Luot(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.Thua, 150, 2);
        Luot(Ma.NguoiChoi, Ma.VuAn, TrangThaiLuotChoi.DangChoi, null, 0);
        // Vụ thứ hai: thắng ngay lần đầu, chơi lại để cày điểm không cộng thêm.
        Luot(Ma.NguoiChoi, vuAn2, TrangThaiLuotChoi.Thang, 700, 3);
        Luot(Ma.NguoiChoi, vuAn2, TrangThaiLuotChoi.Thang, 800, 4);
        // Tác giả chơi thử vụ của mình: không tính ở cả ba cột; chơi vụ của người khác thì tính.
        Luot(Ma.BienKich, Ma.VuAn, TrangThaiLuotChoi.Thang, 1000, 1);
        Luot(Ma.BienKich, vuAn2, TrangThaiLuotChoi.Thang, 600, 1);
        Luot(tacGiaKhac, vuAn2, TrangThaiLuotChoi.Thang, 1000, 1);
        await using var uow = _csdl.UowFactory.Tao();

        var dongs = await uow.BangXepHang.LayAsync();

        // quantri chưa chơi, bienkich2 chỉ chơi thử vụ của mình nên không có trong kết quả.
        Assert.Equal(new[] { Ma.NguoiChoi, Ma.BienKich }, dongs.Select(d => d.MaTaiKhoan));
        Assert.Equal((850, 1, 6), (dongs[0].TongDiem, dongs[0].SoVuDaPha, dongs[0].SoLuotChoi));
        Assert.Equal((600, 1, 1), (dongs[1].TongDiem, dongs[1].SoVuDaPha, dongs[1].SoLuotChoi));
        Assert.Single(await uow.BangXepHang.LayAsync(1));
        Assert.Empty(await uow.BangXepHang.LayAsync(0));
    }
}

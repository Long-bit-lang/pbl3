using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;
using HoSoMat.Tests.HoTroKiemThu;
using Moq;

namespace HoSoMat.Tests.TangNghiepVu;

public sealed class NhatKyAgentServiceTests : IDisposable
{
    private readonly MoiTruongKiemThu _mt = new();

    public void Dispose() => _mt.Dispose();

    private GhiNhatKyDTO Dong(string? dauVao = null, string? ketQua = null) => new()
    {
        LoaiAgent = LoaiAgent.NPC,
        MaTaiKhoan = _mt.Ma.NguoiChoi,
        Model = "qwen3:8b",
        DauVao = dauVao,
        KetQua = ketQua
    };

    [Fact]
    public async Task LayCauHinh_CoTrongCsdl_ThieuThiMacDinh_LoaiSaiBaoLoi()
    {
        Assert.Equal(300, (await _mt.NhatKy.LayCauHinhAsync(LoaiAgent.NPC)).SoLuotToiDaMoiNgay);
        _mt.Csdl.ChayLenh("DELETE FROM CauHinhAI");

        var macDinh = await _mt.NhatKy.LayCauHinhAsync(LoaiAgent.NPC);

        Assert.Equal((0, "Ollama", "qwen3:8b", 1024, 200, 60, true), (macDinh.MaCauHinh, macDinh.NhaCungCap,
            macDinh.Model, macDinh.MaxTokens, macDinh.SoLuotToiDaMoiNgay, macDinh.ThoiGianChoGiay, macDinh.BatAI));
        await Assert.ThrowsAsync<NghiepVuException>(() => _mt.NhatKy.LayCauHinhAsync("Khac"));
    }

    [Fact]
    public async Task Ghi_NoiDungDai_CatDung4000KyTuKemHauTo()
    {
        await _mt.NhatKy.GhiAsync(Dong(new string('a', 5000), new string('b', 4000)));

        var log = _mt.Csdl.Doc(db => db.AgentLogs.Single());
        Assert.Equal(4000, log.DauVao!.Length);
        Assert.EndsWith(NhatKyAgentService.HauToLuocBot, log.DauVao);
        Assert.Equal(new string('b', 4000), log.KetQua);
    }

    [Fact]
    public async Task Ghi_KhongCatDoiCapSurrogate_CatTenToolVuaCot()
    {
        var viTriCat = NhatKyAgentService.DoDaiNoiDungToiDa - NhatKyAgentService.HauToLuocBot.Length;
        var dong = Dong(new string('a', viTriCat - 1) + "\U0001F600" + new string('b', 100));
        dong.TenTool = new string('t', 80);

        await _mt.NhatKy.GhiAsync(dong);

        var log = _mt.Csdl.Doc(db => db.AgentLogs.Single());
        Assert.Equal(new string('a', viTriCat - 1) + NhatKyAgentService.HauToLuocBot, log.DauVao);
        Assert.Equal(50, log.TenTool!.Length);
    }

    [Fact]
    public async Task Ghi_TokenDaHuy_VanGhiDuoc()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await _mt.NhatKy.GhiAsync(Dong(), cts.Token);

        Assert.Equal(1, _mt.Csdl.Doc(db => db.AgentLogs.Count()));
    }

    [Fact]
    public async Task Ghi_LoiCsdlHoacNull_KhongNemRaNgoai()
    {
        var factoryHong = new Mock<IUnitOfWorkFactory>();
        factoryHong.Setup(f => f.Tao()).Throws(new InvalidOperationException("mất kết nối"));
        var saiKhoaNgoai = Dong();
        saiKhoaNgoai.MaTaiKhoan = 999;

        await new NhatKyAgentService(factoryHong.Object).GhiAsync(Dong());
        await _mt.NhatKy.GhiAsync(saiKhoaNgoai);
        await _mt.NhatKy.GhiAsync(null!);

        factoryHong.Verify(f => f.Tao(), Times.Once);
        Assert.Equal(0, _mt.Csdl.Doc(db => db.AgentLogs.Count()));
    }

    [Fact]
    public async Task ConLuot_HetKhiDuSoLuotGoiMoHinh()
    {
        _mt.DatHanMuc(LoaiAgent.NPC, 1);
        Assert.True(await _mt.NhatKy.ConLuotAsync(_mt.Ma.NguoiChoi, LoaiAgent.NPC));

        await _mt.NhatKy.GhiAsync(Dong());

        Assert.False(await _mt.NhatKy.ConLuotAsync(_mt.Ma.NguoiChoi, LoaiAgent.NPC));
    }
}

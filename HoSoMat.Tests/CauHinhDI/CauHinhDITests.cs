using HoSoMat.AI;
using HoSoMat.AI.Agents;
using HoSoMat.AI.Llm;
using HoSoMat.BLL;
using HoSoMat.BLL.Abstractions;
using HoSoMat.BLL.Exceptions;
using HoSoMat.BLL.Services;
using HoSoMat.BLL.Validators;
using HoSoMat.DAL;
using HoSoMat.DAL.Repositories;
using HoSoMat.DTO;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HoSoMat.Tests.CauHinhDI;

/// <summary>Dựng composition root như GUI (không mở kết nối CSDL, không gọi mạng).</summary>
public class CauHinhDITests
{
    private const string ChuoiKetNoi = "Server=.;Database=x;Trusted_Connection=True;TrustServerCertificate=True";

    private static ServiceProvider Dung(string ollamaUrl = MacDinhAI.OllamaUrl) =>
        new ServiceCollection()
            .AddHoSoMatDAL(ChuoiKetNoi)
            .AddHoSoMatBLL()
            .AddHoSoMatAI(new CauHinhKetNoiAI { OllamaUrl = ollamaUrl, AnthropicApiKey = "sk-ant-khoa-gia" })
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

    public static TheoryData<Type> DichVuSingleton => new()
    {
        typeof(IDbContextFactory<HoSoMatDbContext>), typeof(IUnitOfWorkFactory),
        typeof(CaseValidator), typeof(INhatKyAgentService), typeof(IDieuTraService),
        typeof(CauHinhKetNoiAI), typeof(OllamaLlmClient), typeof(ClaudeLlmClient), typeof(ILlmClientFactory),
        typeof(PromptBuilder), typeof(AgentRunner),
        typeof(INpcAgent), typeof(IAssistantAgent), typeof(IJudgeAgent), typeof(ICaseWriterAgent), typeof(IKiemTraKetNoiAI),
    };

    /// <summary>Phiên đăng nhập và các service đọc người dùng từ phiên: mỗi phạm vi (cửa sổ, mạch Blazor) một bản.</summary>
    public static TheoryData<Type> DichVuTheoPhamVi => new()
    {
        typeof(PhienLamViec), typeof(AuthService), typeof(GameService), typeof(CaseService), typeof(DraftService),
        typeof(AdminService),
    };

    [Theory]
    [MemberData(nameof(DichVuSingleton))]
    public void ValidateOnBuild_ResolveDuocVaLaSingleton(Type kieu)
    {
        using var sp = Dung();

        var a = sp.GetRequiredService(kieu);
        using var phamVi = sp.CreateScope();

        Assert.Same(a, phamVi.ServiceProvider.GetRequiredService(kieu));
    }

    [Theory]
    [MemberData(nameof(DichVuTheoPhamVi))]
    public void DichVuTheoPhamVi_MoiPhamViMotBan_KhongResolveTuGoc(Type kieu)
    {
        using var sp = Dung();
        using var a = sp.CreateScope();
        using var b = sp.CreateScope();

        var trongA = a.ServiceProvider.GetRequiredService(kieu);

        Assert.Same(trongA, a.ServiceProvider.GetRequiredService(kieu));
        Assert.NotSame(trongA, b.ServiceProvider.GetRequiredService(kieu));
        Assert.Throws<InvalidOperationException>(() => sp.GetRequiredService(kieu));
    }

    [Fact]
    public async Task DangNhapOPhamViNay_PhamViKhacVanChuaDangNhap()
    {
        using var sp = Dung();
        using var a = sp.CreateScope();
        using var b = sp.CreateScope();

        a.ServiceProvider.GetRequiredService<PhienLamViec>()
            .DatNguoiDung(new TaiKhoanDTO { MaTaiKhoan = 1, TenVaiTro = VaiTroTen.NguoiChoi });

        Assert.Null(b.ServiceProvider.GetRequiredService<PhienLamViec>().NguoiDung);
        // GameService của B đọc phiên của B (chưa đăng nhập) nên từ chối trước khi chạm tới CSDL.
        await Assert.ThrowsAsync<KhongDuQuyenException>(
            () => b.ServiceProvider.GetRequiredService<GameService>().LayLichSuAsync());
    }

    [Fact]
    public void Agent_DungLopHienThuc_VaFactoryDungClientTrongDI()
    {
        using var sp = Dung();

        Assert.IsType<NpcAgent>(sp.GetRequiredService<INpcAgent>());
        Assert.IsType<AssistantAgent>(sp.GetRequiredService<IAssistantAgent>());
        Assert.IsType<JudgeAgent>(sp.GetRequiredService<IJudgeAgent>());
        Assert.IsType<CaseWriterAgent>(sp.GetRequiredService<ICaseWriterAgent>());
        Assert.IsType<KiemTraKetNoiAI>(sp.GetRequiredService<IKiemTraKetNoiAI>());
        var factory = sp.GetRequiredService<ILlmClientFactory>();
        Assert.Same(sp.GetRequiredService<OllamaLlmClient>(), factory.Tao(NhaCungCapAI.Ollama));
        Assert.Same(sp.GetRequiredService<ClaudeLlmClient>(), factory.Tao(NhaCungCapAI.Claude));
    }

    [Fact]
    public void DbContext_DungSqlServer_KhongMoKetNoi()
    {
        using var sp = Dung();

        using var db = sp.GetRequiredService<IDbContextFactory<HoSoMatDbContext>>().CreateDbContext();

        Assert.True(db.Database.IsSqlServer());
    }

    [Theory]
    [InlineData("khong-phai-url")]
    [InlineData("localhost:11434")]
    public async Task DiaChiOllamaSai_KhoiDongKhongLoi_GoiMoiBaoLoi(string url)
    {
        using var sp = Dung(url);

        var client = sp.GetRequiredService<OllamaLlmClient>();
        sp.GetRequiredService<INpcAgent>();
        var ex = await Assert.ThrowsAsync<LlmException>(() => client.GuiAsync(new LlmRequest
        {
            Model = "m", SystemPrompt = "", Messages = new[] { LlmMessage.CuaNguoiDung("a") },
        }));

        Assert.Contains("không hợp lệ", ex.Message);
    }

    [Fact]
    public void ThieuTangBLL_ValidateOnBuildPhatHien() =>
        Assert.Throws<AggregateException>(() => new ServiceCollection()
            .AddHoSoMatAI(new CauHinhKetNoiAI())
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true }));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ThieuChuoiKetNoi_NemArgumentException(string chuoi) =>
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddHoSoMatDAL(chuoi));

    [Fact]
    public void ThieuCauHinhAI_NemArgumentNullException() =>
        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddHoSoMatAI(null!));
}

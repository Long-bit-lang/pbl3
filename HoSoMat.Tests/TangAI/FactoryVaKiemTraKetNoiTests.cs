using HoSoMat.AI;
using HoSoMat.AI.Llm;
using HoSoMat.DTO;
using Moq;

namespace HoSoMat.Tests.TangAI;

public class LlmClientFactoryTests
{
    private readonly OllamaLlmClient _ollama = new(new HttpClient(), new CauHinhKetNoiAI());
    private readonly ClaudeLlmClient _claude = new(new CauHinhKetNoiAI());

    [Theory]
    [InlineData("Ollama", false)]
    [InlineData("ollama", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("Claude", true)]
    [InlineData(" CLAUDE ", true)]
    public void Tao_TheoNhaCungCap_MacDinhOllama(string? ten, bool laClaude)
    {
        var client = new LlmClientFactory(_ollama, _claude).Tao(ten!);

        Assert.Same(laClaude ? _claude : _ollama, client);
        Assert.Equal(laClaude ? NhaCungCapAI.Claude : NhaCungCapAI.Ollama, client.NhaCungCap);
    }

    [Fact]
    public void Tao_NhaCungCapLa_NemLlmException()
    {
        var ex = Assert.Throws<LlmException>(() => new LlmClientFactory(_ollama, _claude).Tao("OpenAI"));

        Assert.Contains("'OpenAI'", ex.Message);
        Assert.Contains("Ollama, Claude", ex.Message);
    }
}

public class KiemTraKetNoiAITests
{
    private readonly Mock<ILlmClientFactory> _factory = new();
    private readonly Mock<ILlmClient> _client = new();

    private KiemTraKetNoiAI Tao()
    {
        _factory.Setup(f => f.Tao("Ollama")).Returns(_client.Object);
        return new KiemTraKetNoiAI(_factory.Object);
    }

    [Fact]
    public async Task ChuyenTiepChoClient_CatKhoangTrangTenModel()
    {
        var mongDoi = new KetQuaKetNoiAIDTO { ThanhCong = true, ThongDiep = "ok" };
        _client.Setup(c => c.KiemTraKetNoiAsync("qwen3:8b", It.IsAny<CancellationToken>())).ReturnsAsync(mongDoi);

        Assert.Same(mongDoi, await Tao().KiemTraAsync("Ollama", "  qwen3:8b "));
    }

    [Fact]
    public async Task NhaCungCapLa_TraThatBai()
    {
        _factory.Setup(f => f.Tao("X")).Throws(new LlmException("Không hỗ trợ X."));

        var kq = await new KiemTraKetNoiAI(_factory.Object).KiemTraAsync("X", "m");

        Assert.False(kq.ThanhCong);
        Assert.Equal("Không hỗ trợ X.", kq.ThongDiep);
    }

    [Theory]
    [InlineData(true, "lỗi llm")]
    [InlineData(false, "Không kiểm tra được kết nối AI: lỗi llm")]
    public async Task ClientNemLoi_TraThatBaiKhongNem(bool laLlm, string mongDoi)
    {
        Exception loi = laLlm ? new LlmException("lỗi llm") : new InvalidOperationException("lỗi llm");
        _client.Setup(c => c.KiemTraKetNoiAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(loi);

        var kq = await Tao().KiemTraAsync("Ollama", null!);

        Assert.False(kq.ThanhCong);
        Assert.Equal(mongDoi, kq.ThongDiep);
    }

    [Fact]
    public async Task NguoiDungHuy_NemOperationCanceled()
    {
        using var huy = new CancellationTokenSource();
        huy.Cancel();
        _client.Setup(c => c.KiemTraKetNoiAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(huy.Token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Tao().KiemTraAsync("Ollama", "m", huy.Token));
    }
}

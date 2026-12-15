using HoSoMat.AI.Agents;
using HoSoMat.AI.Llm;
using HoSoMat.BLL.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace HoSoMat.AI;

/// <summary>Đăng ký tầng AI vào DI container (gọi từ composition root của GUI, sau AddHoSoMatBLL).</summary>
public static class AiServiceCollectionExtensions
{
    /// <summary>
    /// Đăng ký client LLM (Ollama, Claude), factory, PromptBuilder, AgentRunner và 4 agent hiện thực interface của BLL.
    /// Mọi thứ là singleton; công cụ (ITool) không đăng ký vì được tạo mới cho mỗi lượt chạy agent (gắn NguCanhCongCu).
    /// </summary>
    public static IServiceCollection AddHoSoMatAI(this IServiceCollection services, CauHinhKetNoiAI cauHinh)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(cauHinh);

        services.AddSingleton(cauHinh);

        // Ollama: HttpClient riêng, không đặt Timeout (mô hình cục bộ có thể chạy lâu, streaming);
        // thời gian chờ thật do agent áp theo CauHinhAI.ThoiGianChoGiay.
        services.AddSingleton(sp =>
        {
            var ch = sp.GetRequiredService<CauHinhKetNoiAI>();
            var http = new HttpClient
            {
                BaseAddress = TaoDiaChiOllama(ch.OllamaUrl),
                Timeout = Timeout.InfiniteTimeSpan,
            };
            return new OllamaLlmClient(http, ch);
        });
        services.AddSingleton(sp => new ClaudeLlmClient(sp.GetRequiredService<CauHinhKetNoiAI>()));
        services.AddSingleton<ILlmClientFactory, LlmClientFactory>();

        services.AddSingleton(_ => new PromptBuilder());
        services.AddSingleton<AgentRunner>();

        services.AddSingleton<INpcAgent, NpcAgent>();
        services.AddSingleton<IAssistantAgent, AssistantAgent>();
        services.AddSingleton<IJudgeAgent, JudgeAgent>();
        services.AddSingleton<ICaseWriterAgent, CaseWriterAgent>();
        services.AddSingleton<IKiemTraKetNoiAI, KiemTraKetNoiAI>();
        return services;
    }

    /// <summary>
    /// Địa chỉ gốc của Ollama (thêm "/" cuối). Địa chỉ sai thì trả null thay vì ném lỗi lúc khởi động:
    /// OllamaLlmClient tự ghép URL tuyệt đối và báo lỗi tiếng Việt rõ ràng khi gọi.
    /// </summary>
    private static Uri? TaoDiaChiOllama(string? url)
    {
        string goc = string.IsNullOrWhiteSpace(url) ? DTO.MacDinhAI.OllamaUrl : url.Trim();
        if (!goc.EndsWith('/')) goc += "/";
        return Uri.TryCreate(goc, UriKind.Absolute, out var uri) ? uri : null;
    }
}

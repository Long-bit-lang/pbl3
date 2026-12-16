using HoSoMat.DTO;

namespace HoSoMat.AI.Llm;

/// <summary>Cổng giao tiếp với một nhà cung cấp mô hình ngôn ngữ (Ollama hoặc Claude API).</summary>
public interface ILlmClient
{
    /// <summary>"Ollama" hoặc "Claude" (xem NhaCungCapAI).</summary>
    string NhaCungCap { get; }

    /// <summary>
    /// Gửi một lượt hội thoại. Nếu khiCoChu khác null, client gọi nó với từng đoạn văn bản mới (delta)
    /// khi nhận được (streaming); vẫn trả về phản hồi đầy đủ khi xong.
    /// Lỗi kết nối/HTTP/mô hình: ném LlmException.
    /// </summary>
    Task<LlmResponse> GuiAsync(LlmRequest yeuCau, Action<string>? khiCoChu = null, CancellationToken ct = default);

    /// <summary>Kiểm tra kết nối và model có sẵn hay không (không ném lỗi).</summary>
    Task<KetQuaKetNoiAIDTO> KiemTraKetNoiAsync(string model, CancellationToken ct = default);
}

public interface ILlmClientFactory
{
    /// <summary>Lấy client theo nhà cung cấp ("Ollama" | "Claude"). Ném LlmException nếu không hỗ trợ.</summary>
    ILlmClient Tao(string nhaCungCap);
}

/// <summary>Cấu hình kết nối AI đọc từ appsettings.json / biến môi trường (không lưu khóa trong mã nguồn).</summary>
public sealed class CauHinhKetNoiAI
{
    /// <summary>Địa chỉ máy chủ Ollama, mặc định http://localhost:11434 (có thể là máy khác trong mạng LAN).</summary>
    public string OllamaUrl { get; set; } = DTO.MacDinhAI.OllamaUrl;
    /// <summary>Khóa Claude API; null thì đọc biến môi trường ANTHROPIC_API_KEY.</summary>
    public string? AnthropicApiKey { get; set; }
    /// <summary>Giữ model trong bộ nhớ của Ollama bao lâu sau lượt gọi cuối (phút).</summary>
    public int OllamaKeepAlivePhut { get; set; } = 30;
    /// <summary>
    /// Cửa sổ ngữ cảnh (num_ctx) gửi kèm MỌI yêu cầu tới Ollama, mọi agent như nhau: Ollama nạp lại model (và giữ các
    /// yêu cầu khác chờ) mỗi khi num_ctx đổi, nên giá trị này không suy ra từ MaxTokens của từng agent. Phải đủ cho lời
    /// nhắc + lịch sử + câu trả lời của agent lớn nhất. RAM bộ nhớ KV tăng theo nó (qwen3 4B/8B: khoảng 144 KB mỗi
    /// token, 8192 → 1,1 GB). ≤ 0: không gửi, Ollama tự chọn (OLLAMA_CONTEXT_LENGTH).
    /// </summary>
    public int OllamaNumCtx { get; set; } = 8192;
}

/// <summary>Lỗi khi gọi mô hình (mất kết nối, HTTP lỗi, phản hồi sai định dạng, mô hình từ chối...).</summary>
public class LlmException : Exception
{
    public LlmException(string thongDiep, Exception? inner = null) : base(thongDiep, inner) { }
}

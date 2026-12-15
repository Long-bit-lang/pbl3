using HoSoMat.DTO;

namespace HoSoMat.AI.Llm;

/// <summary>
/// Chọn client theo nhà cung cấp cấu hình cho từng loại agent (cột CauHinhAI.NhaCungCap) – mẫu Factory.
/// Hai client đều là singleton nên mỗi lần gọi trả về cùng một đối tượng.
/// </summary>
public sealed class LlmClientFactory : ILlmClientFactory
{
    private readonly OllamaLlmClient _ollama;
    private readonly ClaudeLlmClient _claude;

    public LlmClientFactory(OllamaLlmClient ollama, ClaudeLlmClient claude)
    {
        _ollama = ollama ?? throw new ArgumentNullException(nameof(ollama));
        _claude = claude ?? throw new ArgumentNullException(nameof(claude));
    }

    public ILlmClient Tao(string nhaCungCap)
    {
        string ten = (nhaCungCap ?? "").Trim();

        // Để trống thì dùng nhà cung cấp mặc định là Ollama (cục bộ, miễn phí)
        if (ten.Length == 0 || ten.Equals(NhaCungCapAI.Ollama, StringComparison.OrdinalIgnoreCase))
            return _ollama;
        if (ten.Equals(NhaCungCapAI.Claude, StringComparison.OrdinalIgnoreCase))
            return _claude;

        throw new LlmException($"Nhà cung cấp AI '{ten}' không được hỗ trợ (chỉ hỗ trợ: {string.Join(", ", NhaCungCapAI.TatCa)}).");
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;

namespace HoSoMat.AI.Llm;

// Kiểu dữ liệu trung lập với nhà cung cấp: AgentRunner chỉ làm việc với các kiểu này,
// OllamaLlmClient / ClaudeLlmClient chịu trách nhiệm chuyển đổi sang định dạng riêng (mẫu Adapter).

public enum VaiTroLlm
{
    /// <summary>Tin nhắn phía người dùng (câu hỏi, hoặc kết quả công cụ).</summary>
    NguoiDung,
    /// <summary>Tin nhắn của mô hình (câu trả lời, hoặc yêu cầu gọi công cụ).</summary>
    MoHinh,
}

/// <summary>Mô hình yêu cầu gọi một công cụ.</summary>
public sealed class LlmToolCall
{
    /// <summary>Mã lượt gọi (Claude: tool_use id; Ollama: tự sinh nếu không có).</summary>
    public required string Id { get; init; }
    public required string Ten { get; init; }
    /// <summary>Tham số dạng JSON object.</summary>
    public required JsonElement DauVao { get; init; }
}

/// <summary>Kết quả thực thi công cụ gửi trả cho mô hình.</summary>
public sealed class LlmToolResult
{
    public required string ToolCallId { get; init; }
    public required string TenTool { get; init; }
    public required string NoiDung { get; init; }
    public bool LaLoi { get; init; }
}

public sealed class LlmMessage
{
    public required VaiTroLlm VaiTro { get; init; }
    /// <summary>Văn bản của tin nhắn (có thể rỗng nếu chỉ chứa lời gọi/kết quả công cụ).</summary>
    public string? NoiDung { get; init; }
    /// <summary>Chỉ với VaiTro = MoHinh.</summary>
    public IReadOnlyList<LlmToolCall> ToolCalls { get; init; } = Array.Empty<LlmToolCall>();
    /// <summary>Chỉ với VaiTro = NguoiDung: kết quả các công cụ của lượt trước.</summary>
    public IReadOnlyList<LlmToolResult> ToolResults { get; init; } = Array.Empty<LlmToolResult>();
    /// <summary>
    /// Dữ liệu gốc của nhà cung cấp để gửi lại nguyên vẹn (vd khối thinking/tool_use của Claude).
    /// Chỉ client đã tạo ra nó mới đọc; client khác bỏ qua.
    /// </summary>
    public object? DuLieuGoc { get; init; }

    public static LlmMessage CuaNguoiDung(string noiDung) => new() { VaiTro = VaiTroLlm.NguoiDung, NoiDung = noiDung };
    public static LlmMessage CuaMoHinh(string noiDung) => new() { VaiTro = VaiTroLlm.MoHinh, NoiDung = noiDung };
}

/// <summary>Định nghĩa công cụ gửi cho mô hình (tên, mô tả, JSON Schema của tham số).</summary>
public sealed class LlmToolDefinition
{
    public required string Ten { get; init; }
    public required string MoTa { get; init; }
    public required JsonObject InputSchema { get; init; }
}

public sealed class LlmRequest
{
    public required string Model { get; init; }
    public required string SystemPrompt { get; init; }
    public required IReadOnlyList<LlmMessage> Messages { get; init; }
    public IReadOnlyList<LlmToolDefinition> Tools { get; init; } = Array.Empty<LlmToolDefinition>();
    public int MaxTokens { get; init; } = 1024;
    /// <summary>Nếu khác null: buộc câu trả lời là JSON theo schema này (structured output).</summary>
    public JsonObject? JsonSchemaDauRa { get; init; }
    /// <summary>Loại agent (NPC/TroLy/ThamPhan/BienKich) – client dùng để chọn mức suy nghĩ phù hợp.</summary>
    public string LoaiAgent { get; init; } = "";
}

public enum LyDoDung
{
    /// <summary>Mô hình đã trả lời xong.</summary>
    KetThuc,
    /// <summary>Mô hình yêu cầu gọi công cụ.</summary>
    GoiTool,
    /// <summary>Hết giới hạn token – câu trả lời có thể bị cắt.</summary>
    HetToken,
    /// <summary>Mô hình từ chối trả lời (bộ lọc an toàn).</summary>
    TuChoi,
    Khac,
}

public sealed class LlmResponse
{
    public string NoiDung { get; init; } = "";
    public IReadOnlyList<LlmToolCall> ToolCalls { get; init; } = Array.Empty<LlmToolCall>();
    public LyDoDung LyDoDung { get; init; } = LyDoDung.KetThuc;
    public int? TokenVao { get; init; }
    public int? TokenRa { get; init; }
    /// <summary>Dữ liệu gốc để AgentRunner gắn vào tin nhắn MoHinh của lượt sau (xem LlmMessage.DuLieuGoc).</summary>
    public object? DuLieuGoc { get; init; }
}

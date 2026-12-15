using System.Text.Json;
using System.Text.Json.Nodes;

namespace HoSoMat.AI.Tools;

/// <summary>Một công cụ mà agent có thể gọi (mẫu Strategy). Mỗi lần chạy agent tạo instance mới với ngữ cảnh riêng.</summary>
public interface ITool
{
    /// <summary>Tên công cụ gửi cho mô hình, vd "tra_cuu_ky_uc".</summary>
    string Ten { get; }
    string MoTa { get; }
    /// <summary>JSON Schema của tham số (type object, properties, required, additionalProperties false).</summary>
    JsonObject InputSchema { get; }
    /// <summary>
    /// Thực thi với tham số do mô hình gửi lên. Tham số luôn được kiểm tra lại theo InputSchema trước;
    /// sai thì ném ToolInputException (AgentRunner gửi tool_result có cờ lỗi để mô hình tự sửa).
    /// Trả về chuỗi (thường là JSON) gửi lại cho mô hình.
    /// </summary>
    Task<string> ThucThiAsync(JsonElement input, CancellationToken ct = default);
}

/// <summary>Tham số công cụ không hợp lệ hoặc công cụ bị dùng sai luật – lỗi được gửi lại cho mô hình.</summary>
public class ToolInputException : Exception
{
    public ToolInputException(string thongDiep) : base(thongDiep) { }
}

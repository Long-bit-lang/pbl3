namespace HoSoMat.AI.Agents;

/// <summary>Agent không tạo được kết quả hợp lệ (vượt số vòng, không gọi công cụ bắt buộc, JSON sai...).</summary>
public class AgentException : Exception
{
    public AgentException(string thongDiep, Exception? inner = null) : base(thongDiep, inner) { }
}

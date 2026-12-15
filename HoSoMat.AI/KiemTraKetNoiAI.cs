using HoSoMat.AI.Llm;
using HoSoMat.BLL.Abstractions;
using HoSoMat.DTO;

namespace HoSoMat.AI;

/// <summary>
/// Kiểm tra kết nối tới nhà cung cấp mô hình (màn hình Cấu hình AI của quản trị viên).
/// Không ném lỗi: mọi sự cố được trả về trong <see cref="KetQuaKetNoiAIDTO"/> (trừ khi người dùng chủ động hủy).
/// </summary>
public sealed class KiemTraKetNoiAI : IKiemTraKetNoiAI
{
    private readonly ILlmClientFactory _factory;

    public KiemTraKetNoiAI(ILlmClientFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public async Task<KetQuaKetNoiAIDTO> KiemTraAsync(string nhaCungCap, string model, CancellationToken ct = default)
    {
        ILlmClient client;
        try
        {
            client = _factory.Tao(nhaCungCap);
        }
        catch (LlmException ex)
        {
            return ThatBai(ex.Message);
        }

        try
        {
            return await client.KiemTraKetNoiAsync((model ?? "").Trim(), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Lưới an toàn: client không nên ném lỗi, nhưng nếu có thì vẫn trả kết quả thất bại cho giao diện
            return ThatBai(ex is LlmException ? ex.Message : $"Không kiểm tra được kết nối AI: {ex.Message}");
        }
    }

    private static KetQuaKetNoiAIDTO ThatBai(string thongDiep) => new() { ThanhCong = false, ThongDiep = thongDiep };
}

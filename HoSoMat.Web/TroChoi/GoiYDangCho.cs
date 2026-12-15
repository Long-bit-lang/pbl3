using System.Collections.Concurrent;
using HoSoMat.BLL.Services;
using HoSoMat.DTO;

namespace HoSoMat.Web.TroChoi;

/// <summary>
/// Gợi ý đang soạn của mạch này (scoped), theo lượt chơi. Lượt gợi ý bị tính ngay khi gửi và BLL luôn lưu gợi ý soạn
/// xong, nên việc soạn không bị hủy khi người chơi rời sổ tay; mở lại sổ tay thì chờ tiếp việc cũ thay vì xin lần nữa.
/// </summary>
public sealed class GoiYDangCho(GameService game)
{
    private readonly ConcurrentDictionary<int, Task<GoiYDTO>> _dangCho = new();

    /// <summary>Việc soạn gợi ý chưa xong của lượt chơi, hoặc null.</summary>
    public Task<GoiYDTO>? Lay(int maLuotChoi) => _dangCho.GetValueOrDefault(maLuotChoi);

    /// <summary>Xin một gợi ý (hoặc trả việc đang chờ nếu đã xin). Lỗi nghiệp vụ nằm trong Task trả về.</summary>
    public Task<GoiYDTO> YeuCau(int maLuotChoi)
    {
        if (_dangCho.TryGetValue(maLuotChoi, out var dangCho))
            return dangCho;
        // Không truyền token của trang; Task.Run để phần tiếp theo không phụ thuộc mạch (trang, mạch có thể đã đóng).
        var viec = Task.Run(() => game.YeuCauGoiYAsync(maLuotChoi));
        _dangCho[maLuotChoi] = viec;
        viec.ContinueWith(xong =>
        {
            _ = xong.Exception; // không ai chờ thì lỗi vẫn được "quan sát"
            _dangCho.TryRemove(KeyValuePair.Create(maLuotChoi, viec));
        }, TaskScheduler.Default);
        return viec;
    }
}

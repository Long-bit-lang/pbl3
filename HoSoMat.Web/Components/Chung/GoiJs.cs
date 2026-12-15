using Microsoft.JSInterop;

namespace HoSoMat.Web.Components.Chung;

/// <summary>
/// Lệnh JS chỉ là tiện ích (đặt hay trả tiêu điểm, gắn phím tắt): mạch đã ngắt, đã rời trang, trình duyệt không trả
/// lời, phần tử vừa bị gỡ hay chưa được vẽ, hoặc tệp JS chưa tải thì bỏ qua, không để ngoại lệ làm sập mạch.
/// </summary>
public static class GoiJs
{
    public static async Task ThuAsync(Func<ValueTask> lenh)
    {
        try
        {
            await lenh();
        }
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException
                                       or InvalidOperationException)
        {
        }
    }
}

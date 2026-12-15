using System.Collections.Concurrent;
using HoSoMat.BLL.Exceptions;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Mỗi tài khoản chỉ chạy một yêu cầu AI tại một thời điểm, kể cả khi mở nhiều thẻ trình duyệt. Nhờ vậy hạn mức ngày
/// (kiểm tra một lần trước mỗi yêu cầu) không bị vượt bằng cách gửi song song, hai câu hỏi không ghi đè trạng thái
/// nhân vật của nhau, và một người không chiếm hết máy chủ Ollama dùng chung. Singleton; yêu cầu thứ hai bị từ chối
/// ngay chứ không xếp hàng.
/// </summary>
public sealed class GioiHanYeuCauAI
{
    private readonly ConcurrentDictionary<int, byte> _dangChay = new();

    /// <summary>Giữ lượt của tài khoản tới khi Dispose; đang có yêu cầu khác thì ném <see cref="NghiepVuException"/>.</summary>
    public IDisposable Giu(int maTaiKhoan)
    {
        if (!_dangChay.TryAdd(maTaiKhoan, 0))
            throw new NghiepVuException(
                "Bạn đang có một yêu cầu AI chưa xong (có thể ở thẻ khác). Hãy chờ xong rồi thử lại.");
        return new Luot(this, maTaiKhoan);
    }

    private sealed class Luot(GioiHanYeuCauAI chu, int maTaiKhoan) : IDisposable
    {
        private int _daTra;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _daTra, 1) == 0)
                chu._dangChay.TryRemove(maTaiKhoan, out _);
        }
    }
}

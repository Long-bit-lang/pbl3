using System.Collections.Concurrent;
using HoSoMat.BLL.Exceptions;

namespace HoSoMat.BLL.Services;

/// <summary>
/// Mỗi tài khoản chỉ chạy một yêu cầu AI tại một thời điểm, kể cả khi mở nhiều thẻ trình duyệt. Nhờ vậy hạn mức ngày
/// (kiểm tra một lần trước mỗi yêu cầu) không bị vượt bằng cách gửi song song, hai câu hỏi không ghi đè trạng thái
/// nhân vật của nhau, và một người không chiếm hết máy chủ Ollama dùng chung. Cả máy chủ chỉ soạn một vụ án mỗi lúc,
/// vì một lần soạn chiếm máy chủ mô hình nhiều phút. Singleton; yêu cầu thứ hai bị từ chối ngay chứ không xếp hàng.
/// </summary>
public sealed class GioiHanYeuCauAI
{
    private const int KhoaSoanVuAn = -1; // số âm nên không trùng mã tài khoản (IDENTITY bắt đầu từ 1)

    private readonly ConcurrentDictionary<int, byte> _dangChay = new();

    /// <summary>Giữ lượt của tài khoản tới khi Dispose; đang có yêu cầu khác thì ném <see cref="NghiepVuException"/>.</summary>
    public IDisposable Giu(int maTaiKhoan)
        => GiuKhoa(maTaiKhoan, "Bạn đang có một yêu cầu AI chưa xong (có thể ở thẻ khác). Hãy chờ xong rồi thử lại.");

    /// <summary>
    /// Giữ quyền soạn vụ án của cả máy chủ tới khi Dispose; biên kịch khác đang soạn thì ném
    /// <see cref="NghiepVuException"/>.
    /// </summary>
    public IDisposable GiuSoanVuAn()
        => GiuKhoa(KhoaSoanVuAn, "Agent biên kịch đang soạn vụ án cho một biên kịch khác. Máy chủ chỉ soạn một vụ án "
                                 + "mỗi lúc; hãy thử lại sau ít phút.");

    private IDisposable GiuKhoa(int khoa, string thongDiepKhiBan)
    {
        if (!_dangChay.TryAdd(khoa, 0))
            throw new NghiepVuException(thongDiepKhiBan);
        return new Luot(this, khoa);
    }

    private sealed class Luot(GioiHanYeuCauAI chu, int khoa) : IDisposable
    {
        private int _daTra;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _daTra, 1) == 0)
                chu._dangChay.TryRemove(khoa, out _);
        }
    }
}

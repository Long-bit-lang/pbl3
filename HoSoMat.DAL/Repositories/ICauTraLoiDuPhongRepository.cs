using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface ICauTraLoiDuPhongRepository
{
    /// <summary>Câu dự phòng theo tình huống: câu riêng của nhân vật trước, rồi câu dùng chung (MaNhanVat NULL).</summary>
    Task<List<CauTraLoiDuPhong>> LayAsync(int? maNhanVat, string tinhHuong, CancellationToken ct = default);
}

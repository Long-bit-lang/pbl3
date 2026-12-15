using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface ICauHinhAIRepository
{
    Task<List<CauHinhAI>> LayTatCaAsync(CancellationToken ct = default);
    Task<CauHinhAI?> LayTheoLoaiAsync(string loaiAgent, CancellationToken ct = default);
}

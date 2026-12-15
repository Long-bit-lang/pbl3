using HoSoMat.DAL.Entities;

namespace HoSoMat.DAL.Repositories;

public interface IVaiTroRepository
{
    Task<List<VaiTro>> LayTatCaAsync(CancellationToken ct = default);
    Task<VaiTro?> LayTheoTenAsync(string tenVaiTro, CancellationToken ct = default);
}

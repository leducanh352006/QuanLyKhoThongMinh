using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Web.Areas.HeThong.Services;

/// <summary>Số liệu hiệu quả của một loại gợi ý (G1 hoặc G2), tính từ các gợi ý đã lưu và quyết định của người dùng.</summary>
public sealed record ThongKeGoiY(
    string Loai, int Tong, int ChoDuyet, int GiuNguyen, int DaSua, int TuChoi, int DongGocKhiSua, int DongGocGiuLaiKhiSua, double? SoOTrungBinh)
{
    public int DaXuLy => GiuNguyen + DaSua + TuChoi;

    /// <summary>Tỷ lệ gợi ý được duyệt đúng như AI đề xuất, trên số gợi ý đã xử lý.</summary>
    public double? TyLeGiuNguyen => DaXuLy == 0 ? null : (double)GiuNguyen / DaXuLy;

    /// <summary>Tỷ lệ gợi ý được dùng (giữ nguyên hoặc sửa rồi duyệt), trên số gợi ý đã xử lý.</summary>
    public double? TyLeChapNhan => DaXuLy == 0 ? null : (double)(GiuNguyen + DaSua) / DaXuLy;

    /// <summary>Trong các gợi ý bị sửa: phần dòng gốc của AI vẫn còn nguyên trong bản đã sửa.</summary>
    public double? TyLeDongGocGiuLai => DongGocKhiSua == 0 ? null : (double)DongGocGiuLaiKhiSua / DongGocKhiSua;
}

/// <summary>
/// Đo hiệu quả gợi ý AI từ dữ liệu sẵn có (GoiYAI, ChiTietGoiY): bao nhiêu gợi ý được giữ nguyên, bị sửa, bị từ chối; khi sửa thì
/// bao nhiêu dòng gốc còn giữ; trung bình mỗi gợi ý phải đi qua mấy ô. Đây là căn cứ để chỉnh trọng số G2 về sau.
/// </summary>
public static class HieuQuaGoiY
{
    public sealed record Dong(int MaGoiY, int MaBT, int? MaLo, int? MaViTri, int SoLuong, bool LaBanSua);

    public static ThongKeGoiY Tinh(string loai, IReadOnlyList<(int MaGoiY, string TrangThai)> goiY, IReadOnlyList<Dong> dong)
    {
        var theoGoiY = dong.GroupBy(d => d.MaGoiY).ToDictionary(g => g.Key, g => g.ToList());
        var sua = goiY.Where(g => g.TrangThai == "Đã sửa và duyệt").Select(g => g.MaGoiY).ToList();

        int goc = 0, giuLai = 0;
        foreach (var ma in sua)
        {
            var ds = theoGoiY.GetValueOrDefault(ma) ?? new();
            var banSua = ds.Where(d => d.LaBanSua).Select(Khoa).ToList();
            foreach (var g in ds.Where(d => !d.LaBanSua))
            {
                goc++;
                var i = banSua.IndexOf(Khoa(g));
                if (i >= 0) { giuLai++; banSua.RemoveAt(i); }
            }
        }

        // Số ô phải đi qua của bản có hiệu lực (bản sửa nếu có, không thì bản gốc), chỉ tính gợi ý đã duyệt.
        var soO = goiY.Where(g => g.TrangThai is "Đã duyệt" or "Đã sửa và duyệt")
            .Select(g => theoGoiY.GetValueOrDefault(g.MaGoiY) ?? new())
            .Select(ds => (ds.Any(d => d.LaBanSua) ? ds.Where(d => d.LaBanSua) : ds).Where(d => d.MaViTri != null).Select(d => d.MaViTri).Distinct().Count())
            .Where(n => n > 0).ToList();

        return new ThongKeGoiY(loai, goiY.Count,
            goiY.Count(g => g.TrangThai == "Chờ duyệt"), goiY.Count(g => g.TrangThai == "Đã duyệt"), sua.Count,
            goiY.Count(g => g.TrangThai == "Từ chối"), goc, giuLai, soO.Count == 0 ? null : soO.Average());

        static (int, int?, int?, int) Khoa(Dong d) => (d.MaBT, d.MaLo, d.MaViTri, d.SoLuong);
    }

    public static async Task<List<ThongKeGoiY>> TinhAsync(KhoDbContext db, CancellationToken ct = default)
    {
        var goiY = await db.GoiYAI.AsNoTracking().Select(g => new { g.MaGoiY, g.LoaiGoiY, g.TrangThai }).ToListAsync(ct);
        var dong = await db.ChiTietGoiY.AsNoTracking()
            .Select(d => new Dong(d.MaGoiY, d.MaBT, d.MaLo, d.MaViTri, d.SoLuong, d.LaBanSua)).ToListAsync(ct);
        return new[] { "G1", "G2" }.Select(l =>
        {
            var ds = goiY.Where(g => g.LoaiGoiY == l).Select(g => (g.MaGoiY, g.TrangThai)).ToList();
            var ma = ds.Select(g => g.MaGoiY).ToHashSet();
            return Tinh(l, ds, dong.Where(d => ma.Contains(d.MaGoiY)).ToList());
        }).ToList();
    }
}

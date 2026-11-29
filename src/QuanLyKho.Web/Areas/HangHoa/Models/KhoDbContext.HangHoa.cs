using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Areas.HangHoa.Models;

namespace QuanLyKho.Web.Data;

/// <summary>Bảng của Area Hàng hóa: NhaCungCap, DanhMuc (T3-1); SanPham, BienThe (T3-2); LoHang (T3-3).</summary>
public partial class KhoDbContext
{
    public DbSet<NhaCungCap> NhaCungCap => Set<NhaCungCap>();

    public DbSet<DanhMuc> DanhMuc => Set<DanhMuc>();

    public DbSet<SanPham> SanPham => Set<SanPham>();

    /// <summary>Sản phẩm của từng nhà cung cấp; phiếu nhập lọc mặt hàng theo bảng này.</summary>
    public DbSet<NhaCungCapSanPham> NhaCungCapSanPham => Set<NhaCungCapSanPham>();

    public DbSet<BienThe> BienThe => Set<BienThe>();

    public DbSet<LoHang> LoHang => Set<LoHang>();

    // ---- Kiểm kê (việc T3-4) ----

    public DbSet<PhieuKiem> PhieuKiem => Set<PhieuKiem>();

    public DbSet<DongKiem> DongKiem => Set<DongKiem>();

    public DbSet<ThamGiaKiem> ThamGiaKiem => Set<ThamGiaKiem>();
}

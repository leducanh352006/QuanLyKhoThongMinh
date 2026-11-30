using Microsoft.AspNetCore.Mvc;
using QuanLyKho.Web.Contracts;

namespace QuanLyKho.Web.Areas.HeThong.Controllers;

/// <summary>
/// Trang thử các thành phần dùng chung. Chỉ mở khi bật công cụ thử (CongCuThu:Bat ở Development), mặc định trả 404.
/// Có hai hành động mẫu để xem <c>[CanQuyen]</c> hoạt động: đăng nhập bằng từng vai trò rồi mở từng địa chỉ.
/// </summary>
[Area("HeThong")]
public class ThuNghiemController(QuanLyKho.Web.Infrastructure.CongCuThu congCuThu, IPhanQuyenService phanQuyen) : Controller
{
    public IActionResult QuetMa()
    {
        if (!congCuThu.Bat) return NotFound();
        ViewData["Title"] = "Thử thành phần quét mã";
        return View();
    }

    /// <summary>/HeThong/ThuNghiem/GoiY?loai=G1&amp;maPX=1: thử thành phần duyệt gợi ý dùng chung (T4-8) như khi nhúng vào màn hình phiếu.</summary>
    public IActionResult GoiY(LoaiGoiY loai = LoaiGoiY.G1, int? maPX = null, int? maPN = null)
    {
        if (!congCuThu.Bat) return NotFound();
        ViewData["Title"] = "Thử thành phần duyệt gợi ý";
        return View(new GoiYThu(loai, maPX, maPN));
    }

    /// <summary>/HeThong/ThuNghiem/DinhKem?loai=NK&amp;maCT=1: thử thành phần đính kèm dùng chung (T4-7) trên một chứng từ bất kỳ.</summary>
    public IActionResult DinhKem(LoaiChungTu loai = LoaiChungTu.NK, int maCT = 1)
    {
        if (!congCuThu.Bat) return NotFound();
        ViewData["Title"] = "Thử thành phần đính kèm";
        return View(new DinhKemThu(loai, maCT));
    }

    /// <summary>/HeThong/ThuNghiem/DuyetPhieuXuat: chỉ vai trò có quyền Duyệt trên phiếu xuất (mặc định Quản trị viên, Quản lý kho).</summary>
    [CanQuyen(LoaiChungTu.XK, QuyenThaoTac.Duyet)]
    public IActionResult DuyetPhieuXuat()
        => congCuThu.Bat ? Content("Được phép: bạn có quyền duyệt phiếu xuất.") : NotFound();

    /// <summary>/HeThong/ThuNghiem/TaoPhieuXuat: vai trò có quyền Thêm trên phiếu xuất (mặc định có cả Nhân viên bán hàng).</summary>
    [CanQuyen(LoaiChungTu.XK, QuyenThaoTac.Them)]
    public IActionResult TaoPhieuXuat()
        => congCuThu.Bat ? Content("Được phép: bạn có quyền tạo phiếu xuất.") : NotFound();

    /// <summary>/HeThong/ThuNghiem/KiemTraTrongCode: cách hỏi quyền bằng code trong Service (thay vì thuộc tính).</summary>
    public async Task<IActionResult> KiemTraTrongCode(CancellationToken ct)
    {
        if (!congCuThu.Bat) return NotFound();
        var kq = await phanQuyen.KiemTra(LoaiChungTu.NK, QuyenThaoTac.Them, ct);
        return Content(kq.ThanhCong ? "Được phép tạo phiếu nhập." : kq.ThongBao ?? "Không đủ quyền.");
    }
}

public sealed record GoiYThu(LoaiGoiY Loai, int? MaPX, int? MaPN);
public sealed record DinhKemThu(LoaiChungTu Loai, int MaCT);

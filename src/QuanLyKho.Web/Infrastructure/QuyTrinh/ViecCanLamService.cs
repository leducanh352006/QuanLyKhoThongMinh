using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using QuanLyKho.Web.Areas.DieuChuyen.Models;
using QuanLyKho.Web.Areas.DieuChuyen.Services;
using QuanLyKho.Web.Areas.HangHoa.Models;
using QuanLyKho.Web.Areas.HeThong.Services;
using QuanLyKho.Web.Areas.NhapKho.Models;
using QuanLyKho.Web.Areas.XuatKho.Models;
using QuanLyKho.Web.Contracts;
using QuanLyKho.Web.Data;

namespace QuanLyKho.Web.Infrastructure.QuyTrinh;

/// <summary>
/// Một việc đang chờ trên trang chủ: tên, cách làm, số lượng và đường dẫn. Có đúng một phiếu thì đường dẫn mở thẳng phiếu đó
/// ở màn hình làm bước này; nhiều phiếu thì mở danh sách đã lọc sẵn.
/// </summary>
public sealed record Viec(string Nhom, string Ten, string MoTa, int SoLuong, string Action, string Controller, RouteValueDictionary Route);

/// <summary>
/// Đếm việc đang chờ của người đang đăng nhập (trang chủ "Việc cần làm"). Chỉ đọc, không ghi gì.
/// Mỗi việc chỉ hiện khi vai trò làm được việc đó (xem <see cref="DuocLam"/>), nên bốn vai trò thấy bốn danh sách khác nhau.
/// </summary>
public sealed class ViecCanLamService(DuocLam duocLam, INguoiDungHienTai hienTai, IAuditService audit, KhoDbContext? db = null)
{
    /// <summary>Không có cơ sở dữ liệu (chế độ bộ nhớ) thì trả null để trang chủ ẩn phần này.</summary>
    public async Task<IReadOnlyList<Viec>?> LayAsync(CancellationToken ct = default)
    {
        var nd = hienTai.Lay();
        if (db is null || nd is null) return null;
        var ds = new List<Viec>();

        // ---- Nhập kho ----
        if (await duocLam.Hoi("NhapKho", "PhieuNhap", LoaiChungTu.NK, QuyenThaoTac.Sua, ct))
        {
            ds.Add(await Dem("Nhập kho", "Phiếu nhập chờ xác nhận", "Soát lại mặt hàng, số lượng rồi bấm Xác nhận.",
                db.PhieuNhap.Where(p => p.TrangThai == PhieuNhap.Nhap).Select(p => p.MaPN),
                "NhapKho", "PhieuNhap", "Sua", "Index", new() { ["trangThai"] = PhieuNhap.Nhap }, ct));
            ds.Add(await Dem("Nhập kho", "Hàng về chờ kiểm tra", "Đếm hàng thực nhận, ghi hàng hỏng nếu có.",
                db.PhieuNhap.Where(p => p.TrangThai == PhieuNhap.DaXacNhan).Select(p => p.MaPN),
                "NhapKho", "PhieuNhap", "KiemTra", "Index", new() { ["trangThai"] = PhieuNhap.DaXacNhan }, ct));
        }
        if (await duocLam.Hoi("NhapKho", "SapXep", LoaiChungTu.NK, QuyenThaoTac.Sua, ct))
            ds.Add(await Dem("Nhập kho", "Hàng chờ xếp vào ô", "Duyệt ô gợi ý, quét mã ô và mã lô khi xếp.",
                db.PhieuNhap.Where(p => p.TrangThai == PhieuNhap.DaKiemTra).Select(p => p.MaPN),
                "NhapKho", "SapXep", "Xep", "Index", new(), ct));

        // ---- Xuất kho ----
        var coDuyetXuat = await duocLam.Hoi("XuatKho", "PhieuXuat", LoaiChungTu.XK, QuyenThaoTac.Duyet, ct);
        if (coDuyetXuat)
            ds.Add(await Dem("Xuất kho", "Phiếu xuất chờ duyệt", "Xem gợi ý lô, ô cần lấy rồi duyệt phiếu.",
                db.PhieuXuat.Where(p => p.TrangThai == PhieuXuat.Nhap).Select(p => p.MaPX),
                "XuatKho", "PhieuXuat", "Sua", "Index", new() { ["trangThai"] = PhieuXuat.Nhap }, ct));
        else if (!await duocLam.Hoi("XuatKho", "LayHang", LoaiChungTu.XK, QuyenThaoTac.Sua, ct)
                 && await duocLam.Hoi("XuatKho", "PhieuXuat", LoaiChungTu.XK, QuyenThaoTac.Them, ct))
        {
            // Người chỉ lập phiếu, không duyệt và không làm việc trong kho (nhân viên bán hàng): theo dõi phiếu của chính mình.
            // Thủ kho cũng không duyệt được nhưng đã có các việc lấy hàng, đối chiếu bên dưới nên không cần hai việc này.
            ds.Add(await Dem("Xuất kho", "Phiếu bạn lập đang chờ duyệt", "Quản lý kho sẽ duyệt; còn sửa được khi chưa duyệt.",
                db.PhieuXuat.Where(p => p.TrangThai == PhieuXuat.Nhap && p.MaNguoiLap == nd.MaND).Select(p => p.MaPX),
                "XuatKho", "PhieuXuat", "Sua", "Index", new() { ["trangThai"] = PhieuXuat.Nhap, ["cuaToi"] = true }, ct));
            ds.Add(await Dem("Xuất kho", "Phiếu bạn lập kho đang xử lý", "Kho đang lấy hàng, đối chiếu hoặc chờ xác nhận xuất.",
                db.PhieuXuat.Where(p => (p.TrangThai == PhieuXuat.DaDuyet || p.TrangThai == PhieuXuat.DangLayHang || p.TrangThai == PhieuXuat.DaDoiChieu)
                                        && p.MaNguoiLap == nd.MaND).Select(p => p.MaPX),
                "XuatKho", "PhieuXuat", "Sua", "Index", new() { ["cuaToi"] = true }, ct));
        }

        // Phiếu Đang lấy hàng còn dòng chưa quét thì vẫn là việc lấy hàng; quét xong hết thì chuyển sang việc đối chiếu.
        var conChoLay = from l in db.LayHang
                        join c in db.ChiTietPhieuXuat on l.MaCTX equals c.MaCTX
                        where l.SLThucLay == null
                        select c.MaPX;
        if (await duocLam.Hoi("XuatKho", "LayHang", LoaiChungTu.XK, QuyenThaoTac.Sua, ct))
            ds.Add(await Dem("Xuất kho", "Phiếu chờ lấy hàng", "Đi theo thứ tự ô, quét mã ô, mã lô để lấy.",
                db.PhieuXuat.Where(p => p.TrangThai == PhieuXuat.DaDuyet || (p.TrangThai == PhieuXuat.DangLayHang && conChoLay.Contains(p.MaPX))).Select(p => p.MaPX),
                "XuatKho", "LayHang", "Lay", "Index", new(), ct));
        if (await duocLam.Hoi("XuatKho", "DoiChieu", LoaiChungTu.XK, QuyenThaoTac.Sua, ct))
            ds.Add(await Dem("Xuất kho", "Phiếu chờ đối chiếu", "So hàng đã lấy với phiếu trước khi giao.",
                db.PhieuXuat.Where(p => p.TrangThai == PhieuXuat.DangLayHang && !conChoLay.Contains(p.MaPX)).Select(p => p.MaPX),
                "XuatKho", "DoiChieu", "Xem", "Index", new(), ct));
        if (await duocLam.Hoi("XuatKho", "XacNhanXuat", LoaiChungTu.XK, QuyenThaoTac.Sua, ct))
            ds.Add(await Dem("Xuất kho", "Phiếu chờ xác nhận xuất", "Xác nhận để ghi giảm tồn và hoàn tất phiếu.",
                db.PhieuXuat.Where(p => p.TrangThai == PhieuXuat.DaDoiChieu).Select(p => p.MaPX),
                "XuatKho", "XacNhanXuat", "Xem", "Index", new(), ct));

        // ---- Gợi ý: chỉ đếm loại vai trò này được duyệt (G1 quản lý kho, G2 thủ kho...) ----
        if (await duocLam.Hoi("HeThong", "GoiY", ct: ct))
        {
            var loai = QuyTacGoiY.LoaiDuocDuyet(nd.TenVaiTro).Select(l => l.ToCsdl()).ToList();
            if (loai.Count > 0)
            {
                var cho = TrangThaiGoiY.ChoDuyet.ToCsdl();
                ds.Add(await Dem("Gợi ý", "Gợi ý chờ bạn duyệt", "Xem lý do từng dòng rồi duyệt, sửa hoặc từ chối.",
                    db.GoiYAI.Where(g => g.TrangThai == cho && loai.Contains(g.LoaiGoiY)).Select(g => g.MaGoiY),
                    "HeThong", "GoiY", "ChiTiet", "Index", new(), ct));
            }
        }

        // ---- Kiểm kê ----
        if (await duocLam.Hoi("HangHoa", "PhieuKiem", LoaiChungTu.KK, QuyenThaoTac.Sua, ct))
            ds.Add(await Dem("Kiểm kê", "Phiếu kiểm đang đếm", "Quét mã ô, mã lô và ghi số đếm thực tế.",
                db.PhieuKiem.Where(p => p.TrangThai == PhieuKiem.DangKiem).Select(p => p.MaPK),
                "HangHoa", "KiemDem", "Index", "Index", new(), ct, controllerDanhSach: "PhieuKiem"));

        // ---- Chuyển kho ----
        if (await duocLam.Hoi("DieuChuyen", "PhieuChuyen", LoaiChungTu.CK, QuyenThaoTac.Duyet, ct))
        {
            ds.Add(await Dem("Chuyển kho", "Phiếu chuyển chờ duyệt", "Kiểm tuyến, chi phí rồi duyệt để kho đi xuất hàng.",
                db.PhieuChuyen.Where(p => p.TrangThai == PhieuChuyen.Nhap).Select(p => p.MaPC),
                "DieuChuyen", "PhieuChuyen", "Sua", "Index", new() { ["trangThai"] = PhieuChuyen.Nhap }, ct));
            ds.Add(await Dem("Chuyển kho", "Chênh lệch chuyển kho chờ xử lý", "Kho đến nhận thiếu: chọn nhập phần còn lại hoặc trả về kho đi.",
                db.PhieuChuyen.Where(p => p.TrangThai == PhieuChuyen.NhanMotPhan).Select(p => p.MaPC),
                "DieuChuyen", "PhieuChuyen", "Sua", "Index", new() { ["trangThai"] = PhieuChuyen.NhanMotPhan }, ct));
        }
        if (await duocLam.Hoi("DieuChuyen", "PhieuChuyen", LoaiChungTu.CK, QuyenThaoTac.Sua, ct))
        {
            ds.Add(await Dem("Chuyển kho", "Hàng chuyển chờ xuất ở kho đi", "Quét mã ô, mã lô để đưa hàng lên xe.",
                db.PhieuChuyen.Where(p => p.TrangThai == PhieuChuyen.DaDuyet).Select(p => p.MaPC),
                "DieuChuyen", "PhieuChuyen", "Xuat", "Index", new() { ["trangThai"] = PhieuChuyen.DaDuyet }, ct));
            ds.Add(await Dem("Chuyển kho", "Hàng chuyển chờ nhận ở kho đến", "Đếm hàng nhận, quét mã ô xếp ở kho đến.",
                db.PhieuChuyen.Where(p => p.TrangThai == PhieuChuyen.DangVanChuyen).Select(p => p.MaPC),
                "DieuChuyen", "PhieuChuyen", "Nhan", "Index", new() { ["trangThai"] = PhieuChuyen.DangVanChuyen }, ct));
        }

        // ---- Định mức: số mặt hàng có tồn khả dụng dưới mức tối thiểu ----
        if (await duocLam.Hoi("DieuChuyen", "DinhMucKho", ct: ct))
        {
            var duoi = (await new DinhMucKhoService(db, audit).LayDanhSach(ct)).Count(d => d.DuoiDinhMuc);
            ds.Add(new Viec("Chuyển kho", "Mặt hàng dưới định mức", "Lập phiếu chuyển bổ sung từ kho còn dư.", duoi,
                "Index", "DinhMucKho", new RouteValueDictionary { ["area"] = "DieuChuyen" }));
        }

        return ds;
    }

    /// <summary>
    /// Đếm phiếu của một việc. Đúng một phiếu: đường dẫn tới <paramref name="actionMotPhieu"/> của phiếu đó;
    /// không hoặc nhiều phiếu: tới <paramref name="actionDanhSach"/> kèm bộ lọc.
    /// </summary>
    private static async Task<Viec> Dem(string nhom, string ten, string moTa, IQueryable<int> ma,
        string area, string controller, string actionMotPhieu, string actionDanhSach, RouteValueDictionary loc, CancellationToken ct,
        string? controllerDanhSach = null)
    {
        var dau = await ma.OrderBy(x => x).Take(2).ToListAsync(ct);
        var so = dau.Count < 2 ? dau.Count : await ma.CountAsync(ct);
        if (so == 1)
            return new Viec(nhom, ten, moTa, so, actionMotPhieu, controller, new RouteValueDictionary { ["area"] = area, ["id"] = dau[0] });
        loc["area"] = area;
        return new Viec(nhom, ten, moTa, so, actionDanhSach, controllerDanhSach ?? controller, loc);
    }
}

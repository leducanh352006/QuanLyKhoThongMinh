using QuanLyKho.Web.Areas.DieuChuyen.Models;
using QuanLyKho.Web.Areas.NhapKho.Models;
using QuanLyKho.Web.Areas.XuatKho.Models;
using QuanLyKho.Web.Contracts;

namespace QuanLyKho.Web.Infrastructure.QuyTrinh;

public enum TinhTrangBuoc { Xong, DangLam, ChuaToi }

public sealed record BuocHienThi(string Ten, TinhTrangBuoc TinhTrang);

/// <summary>
/// Bước người dùng cần làm tiếp và màn hình làm bước đó. <paramref name="ChoAi"/> dùng cho câu "Đang chờ thủ kho lấy hàng"
/// khi người đang xem không làm được bước này.
/// </summary>
public sealed record BuocTiep(
    string Ten, string NutChu, string Area, string Controller, string Action, LoaiChungTu Loai, QuyenThaoTac Quyen, string ChoAi);

/// <summary>Kết quả cho thanh bước: các bước kèm tình trạng, bước tiếp (null khi phiếu đã xong hoặc đã hủy).</summary>
public sealed record QuyTrinhKetQua(IReadOnlyList<BuocHienThi> Buoc, BuocTiep? Tiep, bool DaHuy);

/// <summary>
/// Quy trình của từng loại phiếu viết ở một chỗ: từ trạng thái phiếu suy ra đang ở bước nào và bước tiếp làm ở màn hình nào.
/// Hàm thuần, không đọc CSDL, để kiểm thử từng trạng thái. Thanh bước trên đầu phiếu (<see cref="BuocPhieuViewComponent"/>) gọi các hàm này.
/// </summary>
public static class QuyTrinhPhieu
{
    public static readonly string[] BuocNhap = { "Lập phiếu", "Xác nhận", "Kiểm tra hàng", "Xếp vào ô" };
    public static readonly string[] BuocXuat = { "Lập phiếu", "Duyệt", "Lấy hàng", "Đối chiếu", "Xác nhận xuất" };
    public static readonly string[] BuocChuyen = { "Lập phiếu", "Duyệt", "Xuất ở kho đi", "Nhận ở kho đến" };

    public static QuyTrinhKetQua Nhap(string trangThai) => trangThai switch
    {
        PhieuNhap.Nhap => Tao(BuocNhap, 1, new("Xác nhận phiếu", "Xác nhận phiếu", "NhapKho", "PhieuNhap", "Sua", LoaiChungTu.NK, QuyenThaoTac.Sua, "thủ kho hoặc quản lý kho")),
        PhieuNhap.DaXacNhan => Tao(BuocNhap, 2, new("Kiểm tra hàng nhập", "Kiểm tra hàng", "NhapKho", "PhieuNhap", "KiemTra", LoaiChungTu.NK, QuyenThaoTac.Sua, "thủ kho")),
        PhieuNhap.DaKiemTra => Tao(BuocNhap, 3, new("Xếp hàng vào ô", "Xếp vào ô", "NhapKho", "SapXep", "Xep", LoaiChungTu.NK, QuyenThaoTac.Sua, "thủ kho")),
        PhieuNhap.HoanTat => Tao(BuocNhap, BuocNhap.Length, null),
        _ => Huy(BuocNhap),
    };

    /// <param name="conDongChuaLay">Phiếu Đang lấy hàng còn dòng chưa quét mã: vẫn ở bước lấy hàng; quét xong hết thì sang đối chiếu.</param>
    public static QuyTrinhKetQua Xuat(string trangThai, bool conDongChuaLay) => trangThai switch
    {
        PhieuXuat.Nhap => Tao(BuocXuat, 1, new("Duyệt phiếu", "Duyệt phiếu", "XuatKho", "PhieuXuat", "Sua", LoaiChungTu.XK, QuyenThaoTac.Duyet, "quản lý kho")),
        PhieuXuat.DaDuyet => LayHang(),
        PhieuXuat.DangLayHang when conDongChuaLay => LayHang(),
        PhieuXuat.DangLayHang => Tao(BuocXuat, 3, new("Đối chiếu hàng đã lấy", "Đối chiếu", "XuatKho", "DoiChieu", "Xem", LoaiChungTu.XK, QuyenThaoTac.Sua, "thủ kho")),
        PhieuXuat.DaDoiChieu => Tao(BuocXuat, 4, new("Xác nhận xuất kho", "Xác nhận xuất", "XuatKho", "XacNhanXuat", "Xem", LoaiChungTu.XK, QuyenThaoTac.Sua, "thủ kho")),
        PhieuXuat.HoanTat => Tao(BuocXuat, BuocXuat.Length, null),
        _ => Huy(BuocXuat),
    };

    public static QuyTrinhKetQua Chuyen(string trangThai) => trangThai switch
    {
        PhieuChuyen.Nhap => Tao(BuocChuyen, 1, new("Duyệt phiếu", "Duyệt phiếu", "DieuChuyen", "PhieuChuyen", "Sua", LoaiChungTu.CK, QuyenThaoTac.Duyet, "quản lý kho")),
        PhieuChuyen.DaDuyet => Tao(BuocChuyen, 2, new("Xuất hàng ở kho đi", "Xuất hàng", "DieuChuyen", "PhieuChuyen", "Xuat", LoaiChungTu.CK, QuyenThaoTac.Sua, "thủ kho kho đi")),
        PhieuChuyen.DangVanChuyen => Tao(BuocChuyen, 3, new("Nhận hàng ở kho đến", "Nhận hàng", "DieuChuyen", "PhieuChuyen", "Nhan", LoaiChungTu.CK, QuyenThaoTac.Sua, "thủ kho kho đến")),
        PhieuChuyen.NhanMotPhan => Tao(BuocChuyen, 3, new("Xử lý phần nhận thiếu", "Xử lý chênh lệch", "DieuChuyen", "PhieuChuyen", "Sua", LoaiChungTu.CK, QuyenThaoTac.Duyet, "quản lý kho")),
        PhieuChuyen.DaNhan => Tao(BuocChuyen, BuocChuyen.Length, null),
        _ => Huy(BuocChuyen),
    };

    private static QuyTrinhKetQua LayHang() =>
        Tao(BuocXuat, 2, new("Lấy hàng theo thứ tự ô", "Lấy hàng", "XuatKho", "LayHang", "Lay", LoaiChungTu.XK, QuyenThaoTac.Sua, "thủ kho"));

    /// <summary><paramref name="dangLam"/> là chỉ số bước đang làm; bằng số bước nghĩa là đã xong hết.</summary>
    private static QuyTrinhKetQua Tao(string[] ten, int dangLam, BuocTiep? tiep) =>
        new(ten.Select((t, i) => new BuocHienThi(t, i < dangLam ? TinhTrangBuoc.Xong : i == dangLam ? TinhTrangBuoc.DangLam : TinhTrangBuoc.ChuaToi)).ToList(),
            tiep, false);

    private static QuyTrinhKetQua Huy(string[] ten) =>
        new(ten.Select(t => new BuocHienThi(t, TinhTrangBuoc.ChuaToi)).ToList(), null, true);
}

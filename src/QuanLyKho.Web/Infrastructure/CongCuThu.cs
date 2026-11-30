namespace QuanLyKho.Web.Infrastructure;

/// <summary>
/// Công cụ dành cho nhóm phát triển: trang /HeThong/ThuNghiem, "Công cụ thử" ở trang Gợi ý (tạo gợi ý mẫu, giả lập lỗi),
/// dòng tài khoản mẫu dưới trang đăng nhập, khung "Dành cho nhóm phát triển" ở trang chủ.
/// Mặc định TẮT, kể cả ở Development (máy local và Codespaces dùng để demo), để người xem chỉ thấy chức năng nghiệp vụ.
/// Bật khi cần thử: chỉ có hiệu lực ở Development, đặt cấu hình <c>CongCuThu:Bat=true</c>
/// (ví dụ <c>dotnet run --project src/QuanLyKho.Web -- --CongCuThu:Bat=true</c>).
/// </summary>
public sealed class CongCuThu(IConfiguration cauHinh, IHostEnvironment moiTruong)
{
    public const string KhoaCauHinh = "CongCuThu:Bat";

    public bool Bat { get; } = moiTruong.IsDevelopment() && cauHinh.GetValue<bool>(KhoaCauHinh);
}

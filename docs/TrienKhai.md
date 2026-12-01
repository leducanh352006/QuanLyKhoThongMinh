# Triển khai lên máy chủ

Dùng GitHub Actions để tự động triển khai lên VPS sau khi kiểm thử trên `main`. Nếu chạy IIS nội bộ, tải gói từ trang **Releases** của kho mã.

## Lưu ý chung

- Ứng dụng **bắt buộc chạy qua HTTPS** ở môi trường Production: cookie đăng nhập chỉ gửi qua HTTPS. Chạy bằng `http://` thì đăng nhập đúng mật khẩu vẫn quay lại trang đăng nhập.
- Cấu hình đặt bằng biến môi trường (không sửa file trong gói):

  | Biến môi trường | Giá trị | Bắt buộc |
  |---|---|---|
  | `ConnectionStrings__KhoDb` | Chuỗi kết nối tới database `QuanLyKho` | Có |
  | `ASPNETCORE_ENVIRONMENT` | `Production` | Có |
  | `Storage__TepDinhKem` | Thư mục lưu tệp đính kèm, ví dụ `D:\QuanLyKho\dinh-kem`. Mặc định là `App_Data\dinh-kem` trong thư mục ứng dụng | Không |
  | `Database__MigrateOnStartup` | `true` nếu muốn ứng dụng tự áp migration khi khởi động | Không |

- Không đặt `Database__SeedOnStartup` ở máy chủ thật: dữ liệu mẫu chỉ dành cho máy phát triển.
- Database: tạo database rỗng `QuanLyKho`, chạy tệp `QuanLyKho-<phiên bản>-csdl.sql` trong bản phát hành (SSMS hoặc `sqlcmd -I -i`). Script chạy lại được nhiều lần, chỉ áp phần còn thiếu, nên dùng luôn cho các lần nâng cấp sau. Khi nâng cấp CSDL cũ, migration `KhoaNgoaiPhieuKiem` sẽ lỗi nếu `PhieuNhap.MaPK` hoặc `PhieuXuat.MaPK` trỏ tới phiếu kiểm không tồn tại: tìm bằng `SELECT MaPN FROM PhieuNhap WHERE MaPK IS NOT NULL AND MaPK NOT IN (SELECT MaPK FROM PhieuKiem)` (tương tự với `PhieuXuat`), sửa về `NULL` rồi chạy lại.
- `TrustServerCertificate=True` trong các chuỗi kết nối mẫu chỉ dùng khi chạy thử với chứng chỉ tự ký của SQL Server. Máy chủ thật nên cài chứng chỉ hợp lệ cho SQL Server và bỏ tham số này.
- Tài khoản SQL dùng cho ứng dụng nên là tài khoản riêng chỉ có quyền `db_datareader`, `db_datawriter` trên `QuanLyKho`, không dùng `sa`.

## Cách 1: IIS trên Windows Server hoặc Windows 10/11

1. Bật IIS: *Turn Windows features on or off* > *Internet Information Services* (Windows Server: *Server Manager* > *Add Roles* > *Web Server (IIS)*).
2. Cài **ASP.NET Core 10 Hosting Bundle** từ trang tải .NET 10 của Microsoft. Cài xong chạy `iisreset` trong cửa sổ lệnh quyền Administrator.
3. Tải `QuanLyKho-<phiên bản>-win-x64.zip` từ trang Releases, giải nén vào `C:\inetpub\QuanLyKho`.
4. Tạo database theo mục "Lưu ý chung".
5. Mở *IIS Manager*:
   - *Application Pools* > *Add Application Pool*: tên `QuanLyKho`, *.NET CLR version* chọn **No Managed Code**.
   - *Sites* > *Add Website*: tên `QuanLyKho`, *Physical path* `C:\inetpub\QuanLyKho`, chọn pool `QuanLyKho`, *Binding* chọn `https`, cổng 443, chọn chứng chỉ SSL (chứng chỉ của công ty, hoặc chứng chỉ tự ký tạo ở *Server Certificates* để chạy thử).
6. Đặt biến môi trường cho site: chọn site > *Configuration Editor* > section `system.webServer/aspNetCore` > `environmentVariables` > thêm `ConnectionStrings__KhoDb` và `ASPNETCORE_ENVIRONMENT=Production`. Cách khác: sửa thẳng `web.config` trong thư mục ứng dụng:

   ```xml
   <aspNetCore processPath="dotnet" arguments=".\QuanLyKho.Web.dll" stdoutLogEnabled="false" stdoutLogFile=".\logs\stdout" hostingModel="inprocess">
     <environmentVariables>
       <environmentVariable name="ASPNETCORE_ENVIRONMENT" value="Production" />
       <environmentVariable name="ConnectionStrings__KhoDb" value="Server=TEN-MAY\SQLEXPRESS;Database=QuanLyKho;User ID=quanlykho_app;Password=...;Encrypt=True;TrustServerCertificate=True" />
     </environmentVariables>
   </aspNetCore>
   ```

7. Cấp quyền ghi cho thư mục tệp đính kèm: chuột phải `C:\inetpub\QuanLyKho\App_Data` (tạo nếu chưa có) > *Properties* > *Security* > *Edit* > *Add* `IIS AppPool\QuanLyKho` > tick *Modify*.
8. SQL Server cùng máy và dùng Windows Authentication: thêm login `IIS AppPool\QuanLyKho` trong SSMS rồi đổi chuỗi kết nối sang `Trusted_Connection=True`. SQL Server máy khác: dùng tài khoản SQL như ví dụ trên và mở cổng 1433 ở tường lửa máy SQL.
9. Mở `https://<tên-máy>/`, đăng nhập. Lỗi 500.30 hoặc 502.5: bật `stdoutLogEnabled="true"` trong `web.config`, xem tệp trong `logs\`, thường là sai chuỗi kết nối hoặc chưa cài Hosting Bundle.

Nâng cấp phiên bản: dừng site (hoặc đặt tệp `app_offline.htm` vào thư mục), chép đè tệp mới (giữ `web.config` và `App_Data`), chạy script CSDL của bản mới, chạy lại site.

## Cách 2 — VPS swms.atlasplatform12.tech

Nginx trên VPS `163.61.182.201` kết thúc HTTPS và chuyển tiếp đến `127.0.0.1:8086`. Docker Compose chạy web và SQL Server Express. SQL không mở cổng ra host. Dữ liệu SQL, tệp đính kèm và khóa mã hóa cookie dùng các volume `swms_sql`, `swms_attachments` và `swms_keys`.

### Cấu hình VPS

- Thư mục `/opt/swms` thuộc `root`, dùng `deploy/compose.yml`, `deploy/deploy.sh` và `deploy/registry-deploy.sh`. Đặt `SWMS_IMAGE`, `SQL_SA_PASSWORD` và `SQL_APP_PASSWORD` trong `/opt/swms/.env` (quyền `600`). Mật khẩu SQL dùng chữ, số và ký tự `_!`. Tạo `/opt/swms/backups` với chủ sở hữu UID `10001` để SQL Server ghi bản sao lưu.
- Lần đầu, đặt mật khẩu mạnh cho tài khoản `quantri` qua `Deployment__AdminPassword` trong `/opt/swms/.bootstrap.env` (quyền `600`). Lệnh deploy chạy migration bằng tài khoản quản trị SQL, tạo vai trò và tài khoản quản trị ban đầu. Sau khi xác nhận đăng nhập, chuyển tệp này ra khỏi đường dẫn bootstrap. Web dùng tài khoản SQL chỉ đọc/ghi dữ liệu.
- Dùng `deploy/nginx.conf` làm virtual host riêng. Với máy mới, phục vụ đường dẫn ACME qua HTTP từ `/var/www/swms-acme`, cấp chứng chỉ bằng `certbot certonly --webroot -w /var/www/swms-acme -d swms.atlasplatform12.tech` rồi bật cấu hình HTTPS. Kiểm tra bằng `nginx -t` trước khi reload.
- Kiểm tra dung lượng tại `/opt/swms/backups`. Mỗi bản triển khai tạo và xác minh bản sao SQL trước khi chạy migration. Sao lưu định kỳ ra nơi lưu trữ khác nếu vận hành dữ liệu thật.

### Bật GitHub Actions

1. Tạo môi trường GitHub `production` và giới hạn ở nhánh `main`. Đặt biến cấp repo `SWMS_SSH_HOST=163.61.182.201`.
2. Tạo tài khoản SSH `swms-deploy` trên VPS. Cài `deploy/ssh-command.sh` thành `/usr/local/bin/swms-ssh-command` do root sở hữu. Cấu hình khóa công khai trong `authorized_keys` với tiền tố `restrict,command="/usr/local/bin/swms-ssh-command"`. Cấp sudo giới hạn vào `/opt/swms/registry-deploy.sh`, file do root quản lý.
3. Đặt hai secrets của môi trường `production`. `SWMS_SSH_KEY` chứa khóa riêng dành cho deploy. `SWMS_SSH_KNOWN_HOSTS` chứa dòng `known_hosts` của VPS đã đối chiếu khóa host.
4. Gộp thay đổi vào `main` hoặc chạy **Actions → CI/CD → Run workflow** trên `main`. Workflow đưa image lên GHCR theo mã commit và gửi digest đến VPS. Kiểm tra `https://swms.atlasplatform12.tech/healthz` từ runner.

### Khi deploy thất bại

Xem `sudo docker compose --project-directory /opt/swms logs web`. Nếu lịch sử migration không thay đổi, script thử khởi động lại image trước. Nếu đã áp migration, đối chiếu khả năng tương thích của image trước và bản sao SQL trong `/opt/swms/backups` trước khi quay lui.

## Kiểm tra sau khi triển khai

1. Mở trang chủ qua HTTPS, đăng nhập lần lượt bốn vai trò.
2. Trang chủ hiện trạng thái kết nối SQL Server: phải báo đã kết nối.
3. Lập một phiếu nhập nháp rồi hủy (có lý do) để thử ghi CSDL và nhật ký.
4. Thử đính kèm một tệp nhỏ để chắc thư mục tệp có quyền ghi.

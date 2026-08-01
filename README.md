# 👕 WebQuanAo - E-Commerce Clothing Store

Một ứng dụng web thương mại điện tử chuyên cung cấp các sản phẩm thời trang. Dự án bao gồm đầy đủ chức năng dành cho Khách hàng mua sắm và Trang quản trị (Admin) dành cho nhân viên cửa hàng, được tích hợp trợ lý ảo AI hỗ trợ khách hàng.

## 🚀 Công nghệ sử dụng (Tech Stack)
*   **Ngôn ngữ & Framework:** C#, ASP.NET Core MVC.
*   **Giao diện (Frontend):** HTML, CSS, JavaScript, Razor Pages (`.cshtml`).
*   **Cơ sở dữ liệu:** SQL Server.
*   **Tích hợp (Third-party):** Gemini AI API (Xử lý logic Chatbot hỗ trợ khách hàng tự động).

## 💡 Chức năng chính (Key Features)

### Dành cho Khách hàng (User)
*   Đăng ký / Đăng nhập / Quản lý tài khoản.
*   Duyệt sản phẩm, tìm kiếm và lọc quần áo.
*   Thêm vào giỏ hàng và thanh toán (Checkout).
*   Chat với AI Assistant để được tư vấn sản phẩm.

### Dành cho Quản trị viên (Admin)
*   Dashboard thống kê doanh thu và đơn hàng.
*   Quản lý Sản phẩm, Kho hàng (Inventory).
*   Quản lý Đơn hàng, Người dùng và Mã giảm giá (Vouchers).

## ⚙️ Hướng dẫn cài đặt (How to run)
1. Clone dự án về máy: `git clone https://github.com/hmd2524dev/WebQuanAo.git`
2. Mở dự án bằng **Visual Studio**.
3. Import database từ file `HOMME_Database.sql` hoặc `ResetAndSeedData.sql` vào SQL Server.
4. Mở file `appsettings.json`, cập nhật chuỗi kết nối Database và nhập API Key của Gemini AI vào cấu hình `"ChatAi": { "ApiKey": "YOUR_API_KEY_HERE" }`.
5. Build và Run dự án.

-- ==========================================================
-- SCRIPT CƠ SỞ DỮ LIỆU TOÀN DIỆN THƯƠNG MẠI ĐIỆN TỬ PHÂN QUYỀN (WebQuanAoDB)
-- Phiên bản nâng cấp tối cao: Tách bảng ProductVariants (Quản lý kho chi tiết theo Size/Màu)
-- và Hỗ trợ Lưu vết Giá niêm yết (OriginalPrice) trong OrderDetails để phân tích Marketing.
-- ==========================================================

USE master;
GO

IF EXISTS (SELECT * FROM sys.databases WHERE name = 'WebQuanAoDB')
BEGIN
    ALTER DATABASE WebQuanAoDB SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE WebQuanAoDB;
END
GO

CREATE DATABASE WebQuanAoDB;
GO

USE WebQuanAoDB;
GO

-- ==========================================
-- 1. TẠO CÁC BẢNG DỮ LIỆU CỐT LÕI (DDL)
-- ==========================================

-- Bảng Danh mục sản phẩm (Categories)
CREATE TABLE Categories (
    CategoryId INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    Description NVARCHAR(500) NULL
);
GO

-- Bảng Thương hiệu thời trang (Brands)
CREATE TABLE Brands (
    BrandId INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    Description NVARCHAR(500) NULL,
    ImageUrl NVARCHAR(500) NULL
);
GO

-- Bảng Sản phẩm (Products) - Đã bỏ Sizes, Colors, StockQuantity để chuyển ra bảng ProductVariants
CREATE TABLE Products (
    ProductId INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(200) NOT NULL,
    Description NVARCHAR(MAX) NULL,
    Price DECIMAL(18,2) NOT NULL,
    DiscountPrice DECIMAL(18,2) NULL, -- Giá sau giảm hiện tại (nếu có)
    ImageUrl NVARCHAR(500) NULL,
    CategoryId INT NOT NULL,
    BrandId INT NOT NULL,
    CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
    IsActive BIT NOT NULL DEFAULT 1,
    CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryId) REFERENCES Categories(CategoryId) ON DELETE CASCADE,
    CONSTRAINT FK_Products_Brands FOREIGN KEY (BrandId) REFERENCES Brands(BrandId) ON DELETE CASCADE
);
GO

-- Bảng Biến thể sản phẩm (ProductVariants) - Lưu trữ Tồn kho thực tế của từng Size/Màu riêng biệt
CREATE TABLE ProductVariants (
    VariantId INT IDENTITY(1,1) PRIMARY KEY,
    ProductId INT NOT NULL,
    Size NVARCHAR(50) NOT NULL,
    Color NVARCHAR(50) NOT NULL,
    StockQuantity INT NOT NULL DEFAULT 0,
    CONSTRAINT FK_ProductVariants_Products FOREIGN KEY (ProductId) REFERENCES Products(ProductId) ON DELETE CASCADE
);
GO

-- Bảng Người dùng / Nhân viên / Quản trị (Users)
CREATE TABLE Users (
    UserId INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    Email VARCHAR(100) UNIQUE NOT NULL,
    PasswordHash VARCHAR(255) NOT NULL,
    Phone VARCHAR(15) NULL,
    Address NVARCHAR(250) NULL,
    Role VARCHAR(20) NOT NULL DEFAULT 'Customer', -- Admin / Employee / Customer
    LoyaltyPoints INT NOT NULL DEFAULT 0, -- Điểm tích lũy VIP
    VipLevel NVARCHAR(50) NOT NULL DEFAULT N'Thường', -- Thường / Vàng / Kim Cương
    IsLocked BIT NOT NULL DEFAULT 0, -- Khóa tài khoản
    CreatedDate DATETIME NOT NULL DEFAULT GETDATE()
);
GO

-- Bảng Mã giảm giá (Vouchers)
CREATE TABLE Vouchers (
    VoucherId INT IDENTITY(1,1) PRIMARY KEY,
    Code VARCHAR(50) UNIQUE NOT NULL,
    DiscountAmount DECIMAL(18,2) NULL, -- Giảm theo số tiền cố định
    DiscountPercent INT NULL,          -- Giảm theo phần trăm đơn hàng (e.g. 10%)
    MinOrderAmount DECIMAL(18,2) NOT NULL DEFAULT 0, -- Giá trị đơn hàng tối thiểu
    ExpiryDate DATETIME NOT NULL,
    Stock INT NOT NULL DEFAULT 50,     -- Số lượng còn lại
    IsActive BIT NOT NULL DEFAULT 1
);
GO

-- Bảng Đơn hàng (Orders)
CREATE TABLE Orders (
    OrderId INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NOT NULL,
    VoucherId INT NULL,
    OrderDate DATETIME NOT NULL DEFAULT GETDATE(),
    TotalAmount DECIMAL(18,2) NOT NULL,    -- Tổng tiền gốc sản phẩm
    DiscountAmount DECIMAL(18,2) NOT NULL DEFAULT 0, -- Số tiền được giảm từ voucher/VIP
    FinalAmount DECIMAL(18,2) NOT NULL,   -- Số tiền cuối cùng khách phải trả
    ReceiverName NVARCHAR(100) NOT NULL,
    ReceiverPhone VARCHAR(15) NOT NULL,
    ShippingAddress NVARCHAR(250) NOT NULL,
    PaymentMethod NVARCHAR(50) NOT NULL DEFAULT N'COD', -- COD, Bank Transfer
    Status NVARCHAR(50) NOT NULL DEFAULT N'Pending', -- Pending, Processing, Shipping, Completed, Cancelled
    SalesChannel NVARCHAR(50) NOT NULL DEFAULT N'Online', -- Online, Counter
    CONSTRAINT FK_Orders_Users FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE CASCADE,
    CONSTRAINT FK_Orders_Vouchers FOREIGN KEY (VoucherId) REFERENCES Vouchers(VoucherId) ON DELETE SET NULL
);
GO

-- Bảng Chi tiết Đơn hàng (OrderDetails) - Lưu cả OriginalPrice và VariantId trỏ tới biến thể
CREATE TABLE OrderDetails (
    OrderDetailId INT IDENTITY(1,1) PRIMARY KEY,
    OrderId INT NOT NULL,
    ProductId INT NOT NULL,
    VariantId INT NULL, -- Cho phép NULL nếu biến thể bị xóa, để hóa đơn cũ vẫn an toàn
    Size NVARCHAR(50) NOT NULL,
    Color NVARCHAR(50) NOT NULL,
    Quantity INT NOT NULL,
    OriginalPrice DECIMAL(18,2) NOT NULL, -- Giá gốc niêm yết tại thời điểm mua (Tránh mất vết khi tương lai đổi giá)
    Price DECIMAL(18,2) NOT NULL,         -- Giá bán thực tế sau giảm giá tại thời điểm mua
    CONSTRAINT FK_OrderDetails_Orders FOREIGN KEY (OrderId) REFERENCES Orders(OrderId) ON DELETE CASCADE,
    CONSTRAINT FK_OrderDetails_Products FOREIGN KEY (ProductId) REFERENCES Products(ProductId) ON DELETE NO ACTION,
    CONSTRAINT FK_OrderDetails_Variants FOREIGN KEY (VariantId) REFERENCES ProductVariants(VariantId) ON DELETE SET NULL
);
GO

-- Bảng Đánh giá sản phẩm (ProductReviews)
CREATE TABLE ProductReviews (
    ReviewId INT IDENTITY(1,1) PRIMARY KEY,
    ProductId INT NOT NULL,
    UserId INT NOT NULL,
    Rating INT NOT NULL CHECK (Rating >= 1 AND Rating <= 5),
    Comment NVARCHAR(1000) NULL,
    ImageUrl NVARCHAR(500) NULL,
    CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_ProductReviews_Products FOREIGN KEY (ProductId) REFERENCES Products(ProductId) ON DELETE CASCADE,
    CONSTRAINT FK_ProductReviews_Users FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION
);
GO

-- Bảng Tin tức / Blog dạo phối thời trang (Blogs)
CREATE TABLE Blogs (
    BlogId INT IDENTITY(1,1) PRIMARY KEY,
    Title NVARCHAR(250) NOT NULL,
    Content NVARCHAR(MAX) NOT NULL,
    ImageUrl NVARCHAR(500) NULL,
    AuthorId INT NOT NULL,
    CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_Blogs_Users FOREIGN KEY (AuthorId) REFERENCES Users(UserId) ON DELETE CASCADE
);
GO

-- Bảng Tin nhắn Chat (ChatMessages)
CREATE TABLE ChatMessages (
    MessageId INT IDENTITY(1,1) PRIMARY KEY,
    SessionId NVARCHAR(100) NOT NULL,
    SenderId INT NULL,
    SenderName NVARCHAR(150) NULL,
    ReceiverId INT NULL,
    MessageContent NVARCHAR(MAX) NOT NULL,
    Timestamp DATETIME2(7) NOT NULL,
    IsFromAdmin BIT NOT NULL,
    IsBotReply BIT NOT NULL,
    IsWaitingForAgent BIT NOT NULL,
    CONSTRAINT FK_ChatMessages_Users_SenderId FOREIGN KEY (SenderId) REFERENCES Users(UserId) ON DELETE NO ACTION,
    CONSTRAINT FK_ChatMessages_Users_ReceiverId FOREIGN KEY (ReceiverId) REFERENCES Users(UserId) ON DELETE NO ACTION
);
GO

-- Bảng Lưu vết hành vi khách hàng (CustomerBehaviors)
CREATE TABLE CustomerBehaviors (
    BehaviorId INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NULL,
    SessionId NVARCHAR(100) NOT NULL,
    ProductId INT NOT NULL,
    ActionType NVARCHAR(50) NOT NULL, -- 'Click', 'ViewTime', 'AddToCart'
    ActionValue INT NOT NULL, -- seconds for ViewTime, 1 for others
    CreatedDate DATETIME NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_CustomerBehaviors_Users FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE SET NULL,
    CONSTRAINT FK_CustomerBehaviors_Products FOREIGN KEY (ProductId) REFERENCES Products(ProductId) ON DELETE CASCADE
);
GO


-- ==========================================
-- 2. CHÈN DỮ LIỆU MẪU BAN ĐẦU (DML)
-- ==========================================

-- Chèn Danh mục sản phẩm (Categories)
INSERT INTO Categories (Name, Description) VALUES
(N'Áo Sơ Mi Nam', N'Áo sơ mi nam công sở, dạo phố chất liệu cao cấp chống nhăn'),
(N'Áo Thun Nam', N'Áo thun cotton co giãn, áo polo nam trẻ trung năng động'),
(N'Quần Âu & Kaki', N'Quần tây nam thanh lịch và quần kaki chino co giãn dáng đẹp'),
(N'Áo Khoác Nam', N'Áo khoác blazer lịch lãm, bomber trẻ trung và áo gió cản nước');
GO

-- Chèn Thương hiệu thời trang (Brands)
INSERT INTO Brands (Name, Description, ImageUrl) VALUES
(N'Zara Men', N'Thương hiệu thời trang đường phố thanh lịch từ Tây Ban Nha', 'https://placehold.co/150x80/eaeaea/1c1c1e?text=Zara'),
(N'Calvin Klein', N'Phong cách thời trang tối giản và hiện đại của Mỹ', 'https://placehold.co/150x80/eaeaea/1c1c1e?text=CK'),
(N'Gucci Homme', N'Thương hiệu thời trang cao cấp xa xỉ từ Ý', 'https://placehold.co/150x80/eaeaea/1c1c1e?text=Gucci');
GO

INSERT INTO Products (Name, Description, Price, DiscountPrice, ImageUrl, CategoryId, BrandId, IsActive) VALUES
-- Category 1: Áo Sơ Mi Nam (CategoryId = 1, 13 products)
-- Brand Zara (BrandId = 1)
(N'Áo Sơ Mi Nam Oxford Slim Fit - Trắng', N'Chất liệu vải Oxford dày dặn, mềm mịn, thấm hút mồ hôi tốt. Kiểu dáng Slim Fit tôn dáng người mặc, lịch thiệp cho cả công sở lẫn đi chơi.', 350000, 315000, 'https://images.unsplash.com/photo-1596755094514-f87e34085b2c?w=600', 1, 1, 1),
(N'Áo Sơ Mi Nam Premium Poplin - Navy Dark', N'Vải Poplin dệt từ sợi cotton cao cấp siêu nhẹ, ít nhăn. Tông màu xanh Navy trầm nam tính, cuốn hút và trưởng thành.', 420000, NULL, 'https://images.unsplash.com/photo-1603252109303-2751441dd157?w=600', 1, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Sơ Mi Cổ Tàu Vải Đũi - Trắng Kem', N'Phong cách phóng khoáng, dạo phố hay du lịch biển cực hợp. Sợi đũi linen tự nhiên mát lạnh, thấm mồ hôi tuyệt đối.', 295000, 260000, 'https://images.unsplash.com/photo-1598033129183-c4f50c736f10?w=600', 1, 2, 1),
(N'Áo Sơ Mi Linen Cổ Tàu - Xanh Olive', N'Chất liệu linen tự nhiên thoáng mát, thiết kế cổ tàu trẻ trung năng động. Tone màu xanh olive thời thượng, dễ phối đồ.', 320000, 280000, 'https://images.unsplash.com/photo-1593030761757-71fae45fa0e7?w=600', 1, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Sơ Mi Caro Flanel - Đỏ Đen', N'Áo sơ mi flannel họa tiết kẻ caro đỏ đen phong cách bụi bặm, đường phố. Chất liệu vải dạ mỏng, mềm ấm, thích hợp mặc khoác ngoài.', 380000, NULL, 'https://images.unsplash.com/photo-1607345366928-199ea26cfe3e?w=600', 1, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Sơ Mi Denim Retro - Xanh Sáng', N'Phong cách denim cổ điển, bụi bặm và nam tính. Vải jean giấy mềm mại, không gây bí bách khi mặc.', 450000, 399000, 'https://images.unsplash.com/photo-1602810318383-e386cc2a3ccf?w=600', 1, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Sơ Mi Cổ Bẻ Bamboo - Trắng', N'Vải sợi tre (Bamboo) tự nhiên có khả năng kháng khuẩn, bề mặt vải siêu mềm mịn và hạn chế nhăn tối đa. Form dáng Regular Fit thoải mái.', 420000, 378000, 'https://images.unsplash.com/photo-1598033129183-c4f50c736f10?w=600', 1, 1, 1),
-- Brand Gucci (BrandId = 3)
(N'Áo Sơ Mi Lụa Họa Tiết Tropical', N'Áo sơ mi lụa họa tiết nhiệt đới rực rỡ, thích hợp cho các chuyến du lịch hè. Chất lụa cao cấp mát rượi, bóng nhẹ sang trọng.', 1200000, 999000, 'https://images.unsplash.com/photo-1517445312882-bc9910d016b7?w=600', 1, 3, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Sơ Mi Công Sở Micro-Pattern', N'Họa tiết hoa văn nhỏ tinh tế dệt nổi trên bề mặt vải, thích hợp cho các sự kiện trang trọng hoặc làm việc văn phòng.', 460000, NULL, 'https://images.unsplash.com/photo-1602810318383-e386cc2a3ccf?w=600', 1, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Sơ Mi Kẻ Sọc Classic - Xanh Nhạt', N'Thiết kế kẻ sọc dọc xanh trắng thanh lịch, tạo cảm giác thon gọn và cao ráo cho người mặc. Sợi cotton mềm nhẹ.', 390000, 350000, 'https://images.unsplash.com/photo-1578587018452-892bacefd3f2?w=600', 1, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Sơ Mi Nam Safari cổ điển - Khaki', N'Thiết kế phong cách safari phóng khoáng với hai túi ngực đắp cá tính. Chất vải thô đứng form dã ngoại.', 480000, 420000, 'https://images.unsplash.com/photo-1578932750294-f5075e85f44a?w=600', 1, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Sơ Mi Linen Dài Tay - Trắng Tinh', N'Sợi linen thuần tự nhiên tạo độ thoáng mát và bay bổng tối đa, thích hợp dạo phố cuối tuần hoặc đi biển.', 360000, NULL, 'https://images.unsplash.com/photo-1489987707025-afc232f7ea0f?w=600', 1, 2, 1),
-- Brand Gucci (BrandId = 3)
(N'Áo Sơ Mi Lụa Gucci Satin Monogram', N'Họa tiết monogram thêu chìm chéo tinh xảo trên nền vải lụa satin bóng quý phái. Đỉnh cao thời trang thượng lưu.', 2200000, 1890000, 'https://images.unsplash.com/photo-1603252109303-2751441dd157?w=600', 1, 3, 1),

-- Category 2: Áo Thun Nam (CategoryId = 2, 13 products)
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Thun Nam Cotton Supreme - Đen', N'100% Cotton định lượng dày dặn 250gsm, đứng form cực tốt. Thiết kế tối giản, co giãn 4 chiều mang lại sự dễ chịu cả ngày dài.', 180000, 150000, 'https://images.unsplash.com/photo-1521572267360-ee0c2909d518?w=600', 2, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Polo Nam Pique Classic - Xám Ghi', N'Chất vải thun cá sấu mắt chim độc đáo, cổ bẻ thanh lịch, bo tay tôn bắp tay nam tính. Thích hợp đi làm dạo phố dã ngoại chơi golf.', 280000, NULL, 'https://images.unsplash.com/photo-1581655353564-df123a1eb820?w=600', 2, 1, 1),
(N'Áo Thun Oversized Heavyweight - Kem', N'Kiểu dáng Streetwear trẻ trung, vai trễ phóng khoáng. Chất cotton 100% dày dặn mang lại vẻ ngoài năng động, khỏe khoắn.', 220000, 199000, 'https://images.unsplash.com/photo-1503342217505-b0a15ec3261c?w=600', 2, 1, 1),
(N'Áo Polo Nam Striped - Sọc Đen Trắng', N'Họa tiết sọc ngang cổ điển kết hợp cổ bẻ polo thanh lịch. Dễ phối với quần âu hoặc quần short kaki cho những buổi dạo phố nhẹ nhàng.', 290000, NULL, 'https://images.unsplash.com/photo-1485230895905-ec40ba36b9bc?w=600', 2, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Thun Graphic Acid Wash - Xám', N'Vải cotton wash acid bụi bặm kết hợp hình in graphic phong cách rock chic cực ngầu. Form oversized rộng rãi, cá tính.', 250000, 199000, 'https://images.unsplash.com/photo-1618354691373-d851c5c3a990?w=600', 2, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Polo Nam Zip Neck - Đen', N'Điểm nhấn cổ khóa zip kim loại hiện đại thay thế cho hàng khuy truyền thống. Vải thun dệt kim có vân nổi nhẹ ôm dáng thể thao.', 320000, 288000, 'https://images.unsplash.com/photo-1562157873-818bc0726f68?w=600', 2, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Thun Cotton Basic Logo - Trắng', N'Áo thun cotton classic in logo nhỏ tinh tế trước ngực từ thương hiệu Calvin Klein. Chất vải co giãn tối đa, bền màu qua nhiều lần giặt.', 220000, NULL, 'https://images.unsplash.com/photo-1554568218-0f1715e72254?w=600', 2, 2, 1),
-- Brand Gucci (BrandId = 3)
(N'Áo Thun Gucci Interlocking G - Đen', N'Thiết kế áo thun cotton thượng hạng với logo interlocking G thêu chỉ vàng sang trọng trước ngực. Đẳng cấp thời trang xa xỉ Ý.', 1350000, 1200000, 'https://images.unsplash.com/photo-1583743814966-8936f5b7be1a?w=600', 2, 3, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Thun Polo Thể Thao Active - Xám Ghi', N'Vải dệt lưới air-cool siêu thoáng mát, thoát mồ hôi cực nhanh. Thích hợp cho các hoạt động thể thao ngoài trời dã ngoại.', 290000, NULL, 'https://images.unsplash.com/photo-1594938298603-c8148c4dae35?w=600', 2, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Thun Tay Dài Longsleeve - Đen Trơn', N'Kiểu dáng cổ tròn cơ bản, tay dài bo gấu nhẹ. Thích hợp mặc thời tiết thu đông se lạnh hoặc làm áo lót trong blazer.', 240000, 199000, 'https://images.unsplash.com/photo-1503341455253-b2e723bb3dbb?w=600', 2, 1, 1),
(N'Áo Len Cổ Lọ Turtleneck - Xám Nhạt', N'Chất liệu len dệt sợi nhỏ mềm mịn, giữ ấm cổ tốt mà vẫn lịch lãm, dễ phối đồ thu đông cho quý ông.', 450000, 390000, 'https://images.unsplash.com/photo-1539571696357-5a69c17a67c6?w=600', 2, 1, 1),
-- Brand Gucci (BrandId = 3)
(N'Áo Thun Gucci Tiger Print - Trắng', N'Họa tiết mãnh hổ in kỹ thuật số sắc nét rực rỡ nổi bật giữa ngực áo. Thiết kế giới hạn đầy cá tính và quyền lực.', 1450000, NULL, 'https://images.unsplash.com/photo-1529374255404-311a2a4f1fd9?w=600', 2, 3, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Thun Polo Dệt Kim Retro - Beige', N'Chất vải thun dệt kim có lỗ thoáng khí cổ điển mang phong cách quý tộc Ý. Điểm nhấn hoàn hảo cho trang phục hàng ngày.', 350000, 315000, 'https://images.unsplash.com/photo-1626497764746-6dc36546b388?w=600', 2, 1, 1),

-- Category 3: Quần Âu & Kaki (CategoryId = 3, 12 products)
-- Brand Calvin Klein (BrandId = 2)
(N'Quần Âu Nam Wool Blend - Xám Đậm', N'Pha len nhẹ giúp đứng dáng quần, không nhăn nhầu khi ngồi lâu. Kiểu dáng vừa vặn lịch sự, có túi xẻ hai bên sang trọng.', 550000, 495000, 'https://images.unsplash.com/photo-1624378439575-d8705ad7ae80?w=600', 3, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Quần Kaki Nam Chino Stretch - Khaki', N'Chất Kaki mịn co giãn tốt dạo phố năng động. Form dáng Slim ôm nhẹ trẻ trung dễ dàng phối hợp với mọi loại giày da hay sneakers.', 380000, NULL, 'https://images.unsplash.com/photo-1473968512647-3e447244af8f?w=600', 3, 1, 1),
(N'Quần Âu Nam Slim Fit - Đen Tuyền', N'Quần tây dáng ôm trẻ trung, tôn chiều cao. Thích hợp phối cùng áo sơ mi trắng công sở hoặc polo đơn giản đi tiệc.', 480000, 430000, 'https://images.unsplash.com/photo-1617137984095-74e4e5e3613f?w=600', 3, 1, 1),
(N'Quần Kaki Cargo Pocket - Xanh Rêu', N'Quần kaki túi hộp phong cách military mạnh mẽ, tiện dụng. Vải kaki dày dặn, đanh mịn và co giãn nhẹ tạo sự thoải mái tối đa.', 450000, NULL, 'https://images.unsplash.com/photo-1473968512647-3e447244af8f?w=600', 3, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Quần Âu Plaid Trousers - Kẻ Caro Xám', N'Họa tiết kẻ sọc caro nhỏ cổ điển, mang lại diện mạo lịch lãm, đậm chất quý ông Âu Mỹ. Thiết kế cạp quần có chun sườn thông minh.', 590000, 520000, 'https://images.unsplash.com/photo-1594633312681-425c7b97ccd1?w=600', 3, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Quần Short Kaki Chino - Kem', N'Quần short kaki năng động dài ngang gối, chất vải mát thoáng. Rất thích hợp phối cùng áo thun oversized dạo phố dã ngoại mùa hè.', 250000, 199000, 'https://images.unsplash.com/photo-1591195853828-11db59a44f6b?w=600', 3, 1, 1),
-- Brand Gucci (BrandId = 3)
(N'Quần Âu Gucci Wool Trousers - Navy', N'Dòng quần âu cao cấp làm từ len lông cừu nguyên chất mát lạnh. Đường may thủ công tỉ mỉ, form dáng suông sang trọng đỉnh cao.', 1800000, 1620000, 'https://images.unsplash.com/photo-1624378439575-d8705ad7ae80?w=600', 3, 3, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Quần Jean Nam Slim Fit - Xanh Indigo', N'Chất denim co giãn 4 chiều dày dặn cao cấp, wash nhẹ màu xanh indigo vintage cực đẹp. Bền màu và không bay nhão quần.', 650000, 585000, 'https://images.unsplash.com/photo-1541099649105-f69ad21f3246?w=600', 3, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Quần Short Cargo Outdoor - Đen', N'Quần đùi túi hộp năng động, phong cách dã ngoại. Chất liệu dù cotton nhẹ, khô nhanh, chống mài mòn tốt.', 320000, NULL, 'https://images.unsplash.com/photo-1591195853828-11db59a44f6b?w=600', 3, 1, 1),
(N'Quần Jogger Cotton Premium - Xám Ghi', N'Chất nỉ chân cua cao cấp dày dặn, bo gấu gọn gàng năng động thể thao. Thích hợp mặc ở nhà dạo phố tập gym.', 380000, 340000, 'https://images.unsplash.com/photo-1519985176271-adb1088fa94c?w=600', 3, 1, 1),
-- Brand Gucci (BrandId = 3)
(N'Quần Tây Âu Gucci Luxury - Đen Trơn', N'Thiết kế xếp ly sang trọng tôn dáng quý tộc Ý. Đường may tinh tế giấu chỉ khâu tay tinh xảo đẳng cấp xa hoa.', 2400000, NULL, 'https://images.unsplash.com/photo-1617137984095-74e4e5e3613f?w=600', 3, 3, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Quần Kaki Chino Loose Fit - Nâu Đất', N'Dáng quần suông rộng thoải mái (loose fit) đang là xu hướng streetwear thời thượng nhất. Chất kaki thô bền bỉ.', 420000, 370000, 'https://images.unsplash.com/photo-1506152983158-b4a74a01c721?w=600', 3, 2, 1),

-- Category 4: Áo Khoác Nam (CategoryId = 4, 12 products)
-- Brand Gucci (BrandId = 3)
(N'Áo Khoác Blazer Nam Lịch Lãm - Xanh Đen', N'Form dáng Casual Blazer một hàng khuy trẻ trung, đệm vai mỏng tạo độ đứng phom mà vẫn tự nhiên thoải mái khi mặc dạo phố hay dự tiệc.', 950000, 850000, 'https://images.unsplash.com/photo-1507679799987-c73779587ccf?w=600', 4, 3, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Khoác Bomber Minimalist - Đen Trơn', N'Thiết kế khóa kéo bạc bóng bẩy, bo gấu dày dặn cản gió tốt. Phong cách tối giản cuốn hút, phối đồ cực ngầu cùng áo thun trắng.', 650000, 580000, 'https://images.unsplash.com/photo-1551488831-00ddcb6c6bd3?w=600', 4, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Khoác Kaki Trucker Jacket - Nâu Bò', N'Mang nét phong trần bụi bặm với cúc đồng dập nổi bền bỉ, đường may chắc chắn gân guốc. Chất kaki 100% Cotton cực ngầu.', 590000, NULL, 'https://images.unsplash.com/photo-1551488831-00ddcb6c6bd3?w=600', 4, 2, 1),
(N'Áo Khoác Denim Trucker - Xanh Đậm', N'Áo khoác denim cổ bẻ bò truyền thống, vải dày dặn có wash nhẹ ở cùi chỏ và ngực tạo nét bụi bặm đặc trưng của Calvin Klein.', 750000, 675000, 'https://images.unsplash.com/photo-1576995853123-5a10305d93c0?w=600', 4, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Khoác Gió Nỉ Hoodie - Xám Ghi', N'Áo gió cản nước nhẹ bên ngoài kết hợp lớp lót nỉ ấm áp bên trong. Thiết kế có mũ trùm tiện lợi, trẻ trung.', 490000, NULL, 'https://images.unsplash.com/photo-1556821840-3a63f95609a7?w=600', 4, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Khoác Biker Leather Jacket - Đen', N'Chất liệu da PU cao cấp mềm mịn, chống nổ da. Phong cách biker cực ngầu với khóa chéo kéo bạc và nhiều chi tiết khóa kéo nhỏ đính kèm.', 1250000, 1100000, 'https://images.unsplash.com/photo-1551028719-00167b16eac5?w=600', 4, 2, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Khoác Cardigan Len - Kem', N'Áo khoác len dệt kim nút cài cổ điển, phong cách vintage Hàn Quốc nhẹ nhàng ấm áp. Rất dễ phối cùng áo sơ mi hay áo phông trắng.', 520000, 468000, 'https://images.unsplash.com/photo-1620799140408-edc6dcb6d633?w=600', 4, 1, 1),
-- Brand Gucci (BrandId = 3)
(N'Áo Khoác Gucci Bomber Monogram - Nâu', N'Áo khoác bomber họa tiết monogram đặc trưng của Gucci. Chất liệu vải dù satin bóng nhẹ phối viền thun sọc xanh đỏ sang chảnh.', 2900000, 2500000, 'https://images.unsplash.com/photo-1591047139829-d91aecb6caea?w=600', 4, 3, 1),
-- Brand Zara (BrandId = 1)
(N'Áo Khoác Gió Cản Nước Ultra-Light', N'Chất vải poly cản nước siêu nhẹ, dễ dàng gấp gọn mang đi khắp nơi. Thích hợp đi mưa nhỏ du lịch.', 550000, NULL, 'https://images.unsplash.com/photo-1614975058789-41316d0e2e9c?w=600', 4, 1, 1),
(N'Áo Măng Tô Dạ Dáng Dài - Camel', N'Vải dạ lông cừu dày ấm, thiết kế dáng dài thắt đai phong cách điệp viên Anh thanh lịch, thời thượng.', 1450000, 1290000, 'https://images.unsplash.com/photo-1490114538077-0a7f8cb49891?w=600', 4, 1, 1),
-- Brand Calvin Klein (BrandId = 2)
(N'Áo Khoác Shearling Denim Jacket', N'Thiết kế áo khoác bò cổ lót lông cừu nhân tạo cực ấm áp và nam tính. Phong cách cổ điển Mỹ.', 950000, NULL, 'https://images.unsplash.com/photo-1501196354995-cbb51c65aaea?w=600', 4, 2, 1),
-- Brand Gucci (BrandId = 3)
(N'Áo Khoác Gucci Heritage Velvet Blazer', N'Chất nhung tăm tuyết dệt từ sợi tơ tằm sang chảnh. Tông đỏ burgundy quý phái, khuy mạ vàng sang trọng nổi bật.', 3500000, 2990000, 'https://images.unsplash.com/photo-1516257984-b1b4d707412e?w=600', 4, 3, 1);
GO

-- Chèn dữ liệu Biến thể Sản phẩm (ProductVariants) - Tách Tồn kho thực tế
-- Seed chi tiết: Từng sản phẩm kết hợp Sizes và Colors để có số lượng tồn kho riêng biệt
INSERT INTO ProductVariants (ProductId, Size, Color, StockQuantity) VALUES
-- Áo Oxford Slim Fit (ProductId = 1)
(1, 'S', N'Trắng', 30),
(1, 'M', N'Trắng', 40),
(1, 'L', N'Trắng', 30),
-- Áo Premium Poplin (ProductId = 2)
(2, 'M', N'Xanh Navy', 25),
(2, 'L', N'Xanh Navy', 30),
(2, 'XL', N'Xanh Navy', 15),
-- Áo cổ tàu đũi (ProductId = 3)
(3, 'S', N'Trắng Kem', 15),
(3, 'M', N'Trắng Kem', 30),
(3, 'L', N'Trắng Kem', 25),
-- Áo Linen Cổ Tàu (ProductId = 4)
(4, 'S', N'Xanh Olive', 15),
(4, 'M', N'Xanh Olive', 25),
(4, 'L', N'Xanh Olive', 20),
-- Áo Caro Flanel (ProductId = 5)
(5, 'M', N'Đỏ Đen', 30),
(5, 'L', N'Đỏ Đen', 25),
(5, 'XL', N'Đỏ Đen', 20),
-- Áo Denim Retro (ProductId = 6)
(6, 'S', N'Xanh Sáng', 15),
(6, 'M', N'Xanh Sáng', 25),
(6, 'L', N'Xanh Sáng', 20),
-- Áo Sơ Mi Bamboo (ProductId = 7)
(7, 'S', N'Trắng', 20),
(7, 'M', N'Trắng', 30),
(7, 'L', N'Trắng', 25),
-- Áo Sơ Mi Tropical (ProductId = 8)
(8, 'M', N'Đa sắc', 15),
(8, 'L', N'Đa sắc', 20),
(8, 'XL', N'Đa sắc', 10),
-- Áo Sơ Mi Micro-Pattern (ProductId = 9)
(9, 'M', N'Xám Họa Tiết', 20),
(9, 'L', N'Xám Họa Tiết', 25),
(9, 'XL', N'Xám Họa Tiết', 15),
-- Áo Sơ Mi Kẻ Sọc Classic (ProductId = 10)
(10, 'S', N'Xanh Nhạt', 15),
(10, 'M', N'Xanh Nhạt', 25),
(10, 'L', N'Xanh Nhạt', 20),
-- Áo Sơ Mi Safari (ProductId = 11)
(11, 'S', N'Khaki', 15),
(11, 'M', N'Khaki', 25),
(11, 'L', N'Khaki', 20),
-- Áo Sơ Mi Linen Dài Tay (ProductId = 12)
(12, 'S', N'Trắng', 20),
(12, 'M', N'Trắng', 30),
(12, 'L', N'Trắng', 25),
-- Áo Sơ Mi Gucci Satin (ProductId = 13)
(13, 'M', N'Đen Monogram', 10),
(13, 'L', N'Đen Monogram', 15),
(13, 'XL', N'Đen Monogram', 10),

-- Áo thun Cotton Supreme (ProductId = 14)
(14, 'S', N'Đen', 50),
(14, 'M', N'Đen', 60),
(14, 'L', N'Đen', 50),
-- Áo Polo Pique (ProductId = 15)
(15, 'M', N'Xám Ghi', 35),
(15, 'L', N'Xám Ghi', 40),
(15, 'XL', N'Xám Ghi', 35),
-- Áo thun Oversized (ProductId = 16)
(16, 'S', N'Kem', 30),
(16, 'M', N'Kem', 40),
(16, 'L', N'Kem', 30),
-- Áo Polo Striped (ProductId = 17)
(17, 'M', N'Sọc Đen Trắng', 35),
(17, 'L', N'Sọc Đen Trắng', 40),
(17, 'XL', N'Sọc Đen Trắng', 35),
-- Áo Thun Graphic Acid Wash (ProductId = 18)
(18, 'M', N'Xám Wash', 40),
(18, 'L', N'Xám Wash', 45),
(18, 'XL', N'Xám Wash', 30),
-- Áo Polo Zip Neck (ProductId = 19)
(19, 'M', N'Đen', 25),
(19, 'L', N'Đen', 30),
(19, 'XL', N'Đen', 20),
-- Áo Thun Cotton Basic Logo (ProductId = 20)
(20, 'S', N'Trắng', 50),
(20, 'M', N'Trắng', 60),
(20, 'L', N'Trắng', 50),
-- Áo Thun Gucci Interlocking G (ProductId = 21)
(21, 'S', N'Đen', 15),
(21, 'M', N'Đen', 20),
(21, 'L', N'Đen', 15),
-- Áo Thun Polo Active (ProductId = 22)
(22, 'M', N'Xám Ghi', 30),
(22, 'L', N'Xám Ghi', 40),
(22, 'XL', N'Xám Ghi', 25),
-- Áo Thun Longsleeve (ProductId = 23)
(23, 'S', N'Đen Trơn', 20),
(23, 'M', N'Đen Trơn', 30),
(23, 'L', N'Đen Trơn', 25),
-- Áo Len Cổ Lọ (ProductId = 24)
(24, 'S', N'Xám Nhạt', 15),
(24, 'M', N'Xám Nhạt', 25),
(24, 'L', N'Xám Nhạt', 20),
-- Áo Thun Gucci Tiger Print (ProductId = 25)
(25, 'M', N'Trắng', 15),
(25, 'L', N'Trắng', 20),
(25, 'XL', N'Trắng', 10),
-- Áo Thun Polo Dệt Kim (ProductId = 26)
(26, 'M', N'Beige', 25),
(26, 'L', N'Beige', 30),
(26, 'XL', N'Beige', 20),

-- Quần Âu Wool Blend (ProductId = 27)
(27, '30', N'Xám Đậm', 20),
(27, '31', N'Xám Đậm', 20),
(27, '32', N'Xám Đậm', 25),
-- Quần Kaki Chino (ProductId = 28)
(28, '30', N'Khaki', 30),
(28, '31', N'Khaki', 30),
(28, '32', N'Khaki', 25),
-- Quần Âu Slim Fit (ProductId = 29)
(29, '30', N'Đen', 25),
(29, '31', N'Đen', 25),
(29, '32', N'Đen', 20),
-- Quần Kaki Cargo (ProductId = 30)
(30, '30', N'Xanh Rêu', 20),
(30, '31', N'Xanh Rêu', 25),
(30, '32', N'Xanh Rêu', 15),
-- Quần Âu Plaid Trousers (ProductId = 31)
(31, '30', N'Xám Caro', 20),
(31, '31', N'Xám Caro', 25),
(31, '32', N'Xám Caro', 20),
-- Quần Short Kaki Chino (ProductId = 32)
(32, '30', N'Kem', 25),
(32, '31', N'Kem', 30),
(32, '32', N'Kem', 20),
-- Quần Âu Gucci Wool (ProductId = 33)
(33, '30', N'Navy', 15),
(33, '31', N'Navy', 20),
(33, '32', N'Navy', 15),
-- Quần Jean Slim Fit (ProductId = 34)
(34, '30', N'Xanh Indigo', 25),
(34, '31', N'Xanh Indigo', 30),
(34, '32', N'Xanh Indigo', 20),
-- Quần Short Cargo Outdoor (ProductId = 35)
(35, '30', N'Đen', 25),
(35, '31', N'Đen', 30),
(35, '32', N'Đen', 20),
-- Quần Jogger Cotton (ProductId = 36)
(36, '30', N'Xám Ghi', 30),
(36, '31', N'Xám Ghi', 35),
(36, '32', N'Xám Ghi', 25),
-- Quần Tây Âu Gucci Luxury (ProductId = 37)
(37, '30', N'Đen Trơn', 15),
(37, '31', N'Đen Trơn', 20),
(37, '32', N'Đen Trơn', 15),
-- Quần Kaki Chino Loose Fit (ProductId = 38)
(38, '30', N'Nâu Đất', 25),
(38, '31', N'Nâu Đất', 30),
(38, '32', N'Nâu Đất', 20),

-- Áo khoác Blazer (ProductId = 39)
(39, 'M', N'Xanh Đen', 15),
(39, 'L', N'Xanh Đen', 20),
(39, 'XL', N'Xanh Đen', 15),
-- Áo khoác Bomber (ProductId = 40)
(40, 'M', N'Đen Trơn', 20),
(40, 'L', N'Đen Trơn', 25),
(40, 'XL', N'Đen Trơn', 15),
-- Áo khoác Kaki Trucker (ProductId = 41)
(41, 'M', N'Nâu Bò', 15),
(41, 'L', N'Nâu Bò', 20),
(41, 'XL', N'Nâu Bò', 15),
-- Áo Khoác Denim Trucker (ProductId = 42)
(42, 'M', N'Xanh Đậm', 20),
(42, 'L', N'Xanh Đậm', 25),
(42, 'XL', N'Xanh Đậm', 15),
-- Áo Khoác Gió Nỉ Hoodie (ProductId = 43)
(43, 'M', N'Xám Ghi', 30),
(43, 'L', N'Xám Ghi', 35),
(43, 'XL', N'Xám Ghi', 20),
-- Áo Khoác Biker Leather Jacket (ProductId = 44)
(44, 'M', N'Đen', 15),
(44, 'L', N'Đen', 20),
(44, 'XL', N'Đen', 15),
-- Áo Khoác Cardigan Len (ProductId = 45)
(45, 'M', N'Kem', 25),
(45, 'L', N'Kem', 30),
(45, 'XL', N'Kem', 20),
-- Áo Khoác Gucci Bomber Monogram (ProductId = 46)
(46, 'M', N'Nâu Monogram', 10),
(46, 'L', N'Nâu Monogram', 15),
(46, 'XL', N'Nâu Monogram', 10),
-- Áo Khoác Gió Cản Nước Ultra-Light (ProductId = 47)
(47, 'M', N'Đen', 25),
(47, 'L', N'Đen', 30),
(47, 'XL', N'Đen', 20),
-- Áo Măng Tô Dạ (ProductId = 48)
(48, 'M', N'Camel', 15),
(48, 'L', N'Camel', 20),
(48, 'XL', N'Camel', 10),
-- Áo Khoác Shearling Denim Jacket (ProductId = 49)
(49, 'M', N'Xanh Indigo', 20),
(49, 'L', N'Xanh Indigo', 25),
(49, 'XL', N'Xanh Indigo', 15),
-- Áo Khoác Gucci Heritage Velvet Blazer (ProductId = 50)
(50, 'M', N'Burgundy', 10),
(50, 'L', N'Burgundy', 15),
(50, 'XL', N'Burgundy', 10);
GO

-- Chèn người dùng phân quyền (Mật khẩu băm MD5 cho '123456' là 'e10adc3949ba59abbe56e057f20f883e')
INSERT INTO Users (FullName, Email, PasswordHash, Phone, Address, Role, LoyaltyPoints, VipLevel) VALUES
(N'Quản Trị Viên Tối Cao', 'admin@webquanao.com', 'e10adc3949ba59abbe56e057f20f883e', '0912345678', N'123 Đường Láng, Hà Nội', 'Admin', 500, N'Vàng'),
(N'Nhân Viên Bán Hàng 01', 'employee@webquanao.com', 'e10adc3949ba59abbe56e057f20f883e', '0988888888', N'78 Cầu Giấy, Hà Nội', 'Employee', 100, N'Thường'),
(N'Nguyễn Văn Hùng', 'hungnv@gmail.com', 'e10adc3949ba59abbe56e057f20f883e', '0987654321', N'456 Nguyễn Huệ, TP. Hồ Chí Minh', 'Customer', 1200, N'Vàng');
GO

-- Chèn Mã giảm giá Voucher
INSERT INTO Vouchers (Code, DiscountAmount, DiscountPercent, MinOrderAmount, ExpiryDate, Stock, IsActive) VALUES
('HOMME10', NULL, 10, 200000, '2026-12-31 23:59:59', 100, 1),
('HOMMEFREE', 50000, NULL, 500000, '2026-12-31 23:59:59', 50, 1),
('SIEUDEAL', 100000, NULL, 1000000, '2026-12-31 23:59:59', 20, 1);
GO

-- Chèn Đơn hàng đã tích hợp Voucher (Gồm nhiều đơn hàng với trạng thái khác nhau cho người dùng hungnv@gmail.com - UserId = 3)
INSERT INTO Orders (UserId, VoucherId, OrderDate, TotalAmount, DiscountAmount, FinalAmount, ReceiverName, ReceiverPhone, ShippingAddress, PaymentMethod, Status) VALUES
-- Order 1: Đang xử lý
(3, 1, '2026-06-14 10:30:00', 730000, 73000, 657000, N'Nguyễn Văn Hùng', '0987654321', N'456 Nguyễn Huệ, TP. Hồ Chí Minh', N'COD', N'Processing'),
-- Order 2: Đã giao thành công
(3, NULL, '2026-05-10 14:00:00', 450000, 60000, 390000, N'Nguyễn Văn Hùng', '0987654321', N'456 Nguyễn Huệ, TP. Hồ Chí Minh', N'COD', N'Completed'),
-- Order 3: Đã hủy
(3, NULL, '2026-06-01 09:15:00', 290000, 0, 290000, N'Nguyễn Văn Hùng', '0987654321', N'456 Nguyễn Huệ, TP. Hồ Chí Minh', N'COD', N'Cancelled'),
-- Order 4: Đang vận chuyển
(3, 3, '2026-06-12 16:45:00', 2940000, 300000, 2640000, N'Nguyễn Văn Hùng', '0987654321', N'456 Nguyễn Huệ, TP. Hồ Chí Minh', N'Bank Transfer', N'Shipping'),
-- Order 5: Chờ xác nhận
(3, NULL, '2026-06-15 01:00:00', 490000, 0, 490000, N'Nguyễn Văn Hùng', '0987654321', N'456 Nguyễn Huệ, TP. Hồ Chí Minh', N'COD', N'Pending');
GO

-- Chèn chi tiết đơn hàng (OrderDetail) liên kết với biến thể (VariantId) và lưu OriginalPrice
INSERT INTO OrderDetails (OrderId, ProductId, VariantId, Size, Color, Quantity, OriginalPrice, Price) VALUES
-- Chi tiết Order 1 (Áo Oxford size M Trắng [Variant 2], Quần Kaki Chino size 30 Khaki [Variant 83])
(1, 1, 2, 'M', N'Trắng', 1, 350000, 315000),
(1, 28, 83, '31', N'Khaki', 1, 380000, 380000),

-- Chi tiết Order 2 (Áo Sơ Mi Denim Retro [ProductId = 6, VariantId = 17])
(2, 6, 17, 'L', N'Xanh Sáng', 1, 450000, 390000),

-- Chi tiết Order 3 (Áo Polo Nam Striped [ProductId = 17, VariantId = 50])
(3, 17, 50, 'L', N'Sọc Đen Trắng', 1, 290000, 290000),

-- Chi tiết Order 4 (Quần Âu Nam Slim Fit [ProductId = 29, VariantId = 86] x3 cái, Áo Khoác Denim Trucker [ProductId = 42, VariantId = 125] x2 cái)
(4, 29, 86, '31', N'Đen', 3, 480000, 430000),
(4, 42, 125, 'L', N'Xanh Đậm', 2, 750000, 675000),

-- Chi tiết Order 5 (Áo Khoác Gió Nỉ Hoodie [ProductId = 43, VariantId = 129])
(5, 43, 129, 'XL', N'Xám Ghi', 1, 490000, 490000);
GO

-- Chèn Đánh giá mẫu cho các sản phẩm để hiển thị trên web và hỗ trợ sort "Nổi bật"
INSERT INTO ProductReviews (ProductId, UserId, Rating, Comment, CreatedDate) VALUES
-- Đánh giá sản phẩm Oxford White (ProductId = 1)
(1, 3, 5, N'Áo sơ mi vải dày dặn mặc tôn dáng rất đẹp, ít bị nhăn sau khi giặt máy. Giao hàng cực nhanh!', '2026-05-20 14:32:00'),
(1, 3, 4, N'Sản phẩm đẹp đúng mô tả, phom slim fit hơi ôm nhẹ nên ai bụng bự nên lấy tăng 1 size.', '2026-05-22 09:15:00'),

-- Đánh giá sản phẩm Áo Sơ Mi Linen Cổ Tàu (ProductId = 4)
(4, 3, 5, N'Vải đũi linen mặc cực mát, mồ hôi thấm hút tốt. Thích hợp mặc mùa hè dạo phố hoặc đi du lịch.', '2026-06-05 10:20:00'),
(4, 3, 5, N'Form dáng đẹp, màu olive rất tôn da nhé anh em.', '2026-06-06 14:15:00'),
(4, 3, 4, N'Chất vải mỏng vừa phải, giặt xong hơi nhăn chút nhưng ủi là phẳng lại ngay. Vote 4 sao.', '2026-06-08 09:00:00'),

-- Đánh giá sản phẩm Áo Polo Nam Striped (ProductId = 17)
(17, 3, 5, N'Áo thun sọc ngang chất polo sờ mát tay cực kỳ. Mua cho chồng mặc đi đánh golf ai cũng khen trẻ.', '2026-06-10 16:30:00'),
(17, 3, 4, N'Giao hàng nhanh, đóng gói cẩn thận. Áo giặt không bị xù lông hay phai màu.', '2026-06-11 11:22:00'),

-- Đánh giá sản phẩm Quần Âu Slim Fit (ProductId = 29)
(29, 3, 5, N'Quần tây may đẹp xuất sắc, chuẩn phom ôm dáng công sở trẻ trung. Vải co giãn nhẹ nên ngồi làm việc cả ngày rất thoải mái.', '2026-06-11 08:30:00'),
(29, 3, 5, N'Chất vải trơn mịn, không bám bụi. Rất đáng đồng tiền bát gạo.', '2026-06-12 12:45:00'),
(29, 3, 4, N'Độ dài quần vừa vặn tới mắt cá chân, đi giày lười hay oxford đều hợp nhé mọi người.', '2026-06-13 15:20:00'),
(29, 3, 5, N'Mua cái thứ 2 ở shop rồi, chất lượng phục vụ và đóng gói rất chuyên nghiệp.', '2026-06-14 10:00:00'),

-- Đánh giá sản phẩm Áo Khoác Denim Trucker (ProductId = 42)
(42, 3, 5, N'Áo khoác denim chất vải bò dày dặn dã man. Mặc phối với áo phông trắng bên trong bao ngầu luôn!', '2026-06-13 18:20:00'),

-- Đánh giá sản phẩm Áo Thun Cotton Supreme (ProductId = 14)
(14, 3, 5, N'Áo thun basic giá rẻ nhưng vải rất xịn sò. Cotton 100% dày dặn đứng form dáng đẹp.', '2026-06-01 10:10:00'),
(14, 3, 4, N'Mặc đi học hay đi làm đều ok, mát mẻ năng động.', '2026-06-03 11:20:00'),
(14, 3, 5, N'Shop giao đúng mẫu đúng size. Sẽ tiếp tục ủng hộ lần sau.', '2026-06-04 15:30:00');
GO

-- Chèn Tin tức / Blog thời trang dạo phố
INSERT INTO Blogs (Title, Content, ImageUrl, AuthorId, CreatedDate) VALUES
(N'5 Cách Phối Đồ Với Áo Sơ Mi Oxford Lịch Lãm Cho Quý Ông', N'Áo sơ mi Oxford luôn là món đồ kinh điển trong tủ quần áo nam giới. Hãy cùng HOMME khám phá 5 công thức mix & match cực đỉnh từ quần âu công sở sang trọng đến quần kaki chino năng động dạo phố cuối tuần...', 'https://images.unsplash.com/photo-1505022610485-0249ba5b3675?w=600', 1, GETDATE()),
(N'Xu Hướng Thời Trang Nam Tối Giản (Minimalism) Lên Ngôi 2026', N'Lối ăn mặc đơn giản với tông màu trung tính như đen, trắng, xám không bao giờ lỗi mốt. Xu hướng tối giản chú trọng vào chất liệu vải cao cấp và đường cắt may gọn gàng giúp phái mạnh trông tinh tế và cuốn hút nhất...', 'https://images.unsplash.com/photo-1479064555552-3ef4979f8908?w=600', 1, GETDATE());
GO

PRINT 'Database Upgraded and Seeded successfully with ProductVariants and transactional pricing history audit!';
GO

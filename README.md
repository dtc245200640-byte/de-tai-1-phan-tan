# Hệ thống xử lý đơn hàng phân tán

## 1. Giới thiệu
Hệ thống xử lý đơn hàng bất đồng bộ và thông báo trạng thái đơn hàng theo thời gian thực.

## 2. Công nghệ
* C# (.NET 10)
* ASP.NET Core Minimal API
* RabbitMQ
* SignalR
* Docker
* Lưu trữ JSON (`orders-data.json`)

## 3. Các thành phần
* `OrderApi` (`http://localhost:5293`): Tiếp nhận yêu cầu tạo đơn (`POST /orders`) và tra cứu đơn hàng (`GET /orders`, `GET /orders/{id}`).
* `OrderWorker`: Dịch vụ chạy nền tiêu thụ hàng đợi `order.process` từ RabbitMQ để xử lý đơn hàng bất đồng bộ.
* `NotificationService` (`http://localhost:5099`): Nhận sự kiện từ exchange `order.events` và gửi thông báo trạng thái thời gian thực qua SignalR (`/hubs/orders`, `/index.html`).

## 4. Trạng thái đơn hàng
`Pending` -> `Processing` -> `Completed` hoặc `Failed`

## 5. Tác giả
Sinh viên thực hiện: Trần Mạnh Hùng (MSV: DTC245200640)
# ESSAPI

## Production/VPS checklist

API ini sudah disiapkan untuk jalan di belakang reverse proxy seperti Nginx.

Environment yang wajib diisi di VPS:

```powershell
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://+:8080
ConnectionStrings__DefaultConnection=Server=YOUR_SQL_HOST,1433;Database=EssDb;User Id=YOUR_SQL_USER;Password=YOUR_SQL_PASSWORD;TrustServerCertificate=True;MultipleActiveResultSets=true
Jwt__Key=replace-with-a-strong-secret-at-least-32-characters
Jwt__Issuer=ESSApi
Jwt__Audience=ESSApiUser
Cloudinary__CloudName=your-cloud-name
Cloudinary__ApiKey=your-api-key
Cloudinary__ApiSecret=your-api-secret
Cors__AllowedOrigins__0=https://your-frontend-domain.com
Database__AutoMigrate=false
Seed__Enabled=false
Swagger__Enabled=false
Https__Redirect=false
```

Build Docker image dari folder `ESSApi`:

```powershell
docker build -t ess-api .
docker run -d --name ess-api -p 8080:8080 --env-file .env ess-api
```

Sebelum deploy pertama, jalankan migration ke database production:

```powershell
dotnet ef database update --project ESSApi/ESSApi.csproj
```

Endpoint health check:

```text
GET /health
```

## Business rules

- Attendance normal wajib berada dalam radius office user.
- User dengan out of office berstatus approved (`Status = 1`) pada tanggal absensi boleh check-in, break, dan check-out dari lokasi mana saja.
- Leave, overtime, dan out of office dibuat dengan status pending (`Status = 0`) dan hanya supervisor di data hierarchy yang bisa approve.
- Request yang sudah approved/deleted tidak bisa di-approve ulang.

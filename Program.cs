using System.Data;
using System.Threading.RateLimiting;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var key = config["Jwt:Key"] ?? throw new InvalidOperationException("Set Jwt__Key (32+ bytes).");
if (Encoding.UTF8.GetByteCount(key) < 32) throw new InvalidOperationException("JWT key is too short.");
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
var connection = config.GetConnectionString("Orders") ?? throw new InvalidOperationException("Set ConnectionStrings__Orders.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => {
    o.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = true, ValidIssuer = "enterprise-demo", ValidateAudience = true, ValidAudience = "enterprise-web", ValidateIssuerSigningKey = true, IssuerSigningKey = signingKey, ValidateLifetime = true, ClockSkew = TimeSpan.Zero };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o=>{ o.RejectionStatusCode=429; o.AddFixedWindowLimiter("login", opt=>{opt.PermitLimit=10;opt.Window=TimeSpan.FromMinutes(1);opt.QueueLimit=0;}); });
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddHttpClient();
var app = builder.Build();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/api/login", (Login body) => {
    var role = body.Username switch { "manager" => "Manager", "viewer" => "Viewer", _ => null };
    var password = role is null ? null : config[$"Demo:{role}Password"];
    if (string.IsNullOrEmpty(password) || body.Password != password) return Results.Unauthorized();
    var token = new JwtSecurityToken("enterprise-demo", "enterprise-web",
        new[] { new Claim(ClaimTypes.Name, body.Username), new Claim(ClaimTypes.Role, role!) },
        expires: DateTime.UtcNow.AddMinutes(30), signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
    return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token), role });
}).RequireRateLimiting("login");
app.MapGet("/api/orders", async (string? status, CancellationToken ct) => {
    if (status is not null and not ("Pending" or "Approved" or "Rejected")) return Results.BadRequest();
    return Results.Ok(await ReadOrders(status, ct));
}).RequireAuthorization();
app.MapPost("/api/orders", async (NewOrder body, CancellationToken ct) => {
    if (string.IsNullOrWhiteSpace(body.Customer) || body.Customer.Length > 120 || body.Amount <= 0 || body.Amount > 1000000) return Results.BadRequest(new { error = "Invalid customer or amount." });
    await using var db = new SqlConnection(connection); await db.OpenAsync(ct);
    await using var cmd = new SqlCommand("INSERT INTO Orders(Customer,Amount,Status) OUTPUT INSERTED.Id VALUES(@customer,@amount,'Pending')", db);
    cmd.Parameters.Add("@customer", SqlDbType.NVarChar,120).Value = body.Customer.Trim();
    var p=cmd.Parameters.Add("@amount",SqlDbType.Decimal); p.Precision=12; p.Scale=2; p.Value=body.Amount;
    var id=(int)(await cmd.ExecuteScalarAsync(ct))!;
    return Results.Created($"/api/orders/{id}",new { id });
}).RequireAuthorization(p=>p.RequireRole("Manager"));
app.MapGet("/api/orders/{id:int}", async (int id,CancellationToken ct) => {
    var order=(await ReadOrders(null,ct)).FirstOrDefault(x=>x.Id==id);
    return order is null ? Results.NotFound() : Results.Ok(order);
}).RequireAuthorization();
app.MapPatch("/api/orders/{id:int}", async (int id, Decision body, ClaimsPrincipal user, CancellationToken ct) => {
    if (body.Status is not ("Approved" or "Rejected")) return Results.BadRequest();
    await using var db=new SqlConnection(connection); await db.OpenAsync(ct);
    await using var tx=(SqlTransaction)await db.BeginTransactionAsync(ct);
    await using var cmd=new SqlCommand("UPDATE Orders SET Status=@status WHERE Id=@id AND Status='Pending'",db,tx);
    cmd.Parameters.Add("@id",SqlDbType.Int).Value=id; cmd.Parameters.Add("@status",SqlDbType.NVarChar,20).Value=body.Status;
    if(await cmd.ExecuteNonQueryAsync(ct)!=1) return Results.Conflict(new { error="Only pending orders can be changed." });
    await using var audit=new SqlCommand("INSERT INTO OrderAudit(OrderId,Decision,Actor) VALUES(@id,@status,@actor)",db,tx);
    audit.Parameters.Add("@id",SqlDbType.Int).Value=id; audit.Parameters.Add("@status",SqlDbType.NVarChar,20).Value=body.Status;
    audit.Parameters.Add("@actor",SqlDbType.NVarChar,120).Value=user.Identity?.Name??"manager";
    await audit.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct);
    return Results.Ok(new { id, body.Status });
}).RequireAuthorization(p=>p.RequireRole("Manager"));
app.MapGet("/api/insights", async (IHttpClientFactory factory, CancellationToken ct) => {
    var orders=await ReadOrders(null,ct);
    var pending=orders.Count(o=>o.Status=="Pending"); var approved=orders.Count(o=>o.Status=="Approved");
    var summary=$"{pending} pending orders; {approved} approved. Review pending orders before their backlog grows.";
    var url=config["AI:Endpoint"]; var token=config["AI:Key"]; var model=config["AI:Model"];
    if (!string.IsNullOrEmpty(url)&&!string.IsNullOrEmpty(token)&&!string.IsNullOrEmpty(model)) {
        try {
            using var request=new HttpRequestMessage(HttpMethod.Post,url);
            request.Headers.Authorization=new("Bearer",token);
            request.Content=JsonContent.Create(new { model, messages=new[] { new { role="system",content="Summarize these aggregate demo order statistics in two sentences. Do not suggest automatic approvals." }, new {role="user",content=summary} } });
            using var response=await factory.CreateClient().SendAsync(request,ct);
            if(response.IsSuccessStatusCode) {
                using var json=System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                return Results.Ok(new { source="AI",summary=json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() });
            }
        } catch(Exception ex) when(ex is HttpRequestException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException) { }
    }
    return Results.Ok(new { source="Rule-based demo",summary });
}).RequireAuthorization();
app.Run();
async Task<List<Order>> ReadOrders(string? status,CancellationToken ct) {
    await using var db=new SqlConnection(connection); await db.OpenAsync(ct);
    await using var cmd=new SqlCommand("SELECT Id,Customer,Amount,Status,CreatedUtc FROM Orders WHERE (@status IS NULL OR Status=@status) ORDER BY Id DESC",db);
    cmd.Parameters.Add("@status",SqlDbType.NVarChar,20).Value=(object?)status??DBNull.Value;
    await using var r=await cmd.ExecuteReaderAsync(ct); var rows=new List<Order>();
    while(await r.ReadAsync(ct)) rows.Add(new(r.GetInt32(0),r.GetString(1),r.GetDecimal(2),r.GetString(3),r.GetDateTime(4)));
    return rows;
}
record Login(string Username,string Password);
record NewOrder(string Customer,decimal Amount);
record Decision(string Status);
record Order(int Id,string Customer,decimal Amount,string Status,DateTime CreatedUtc);

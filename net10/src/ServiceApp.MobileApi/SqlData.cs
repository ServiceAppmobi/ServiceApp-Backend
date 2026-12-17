using Microsoft.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;
namespace ServiceApp.MobileApi;
// Real SQL: same DefaultConnection, same tables/columns as legacy maps
// (AspNetUsers, AspNetUserDetails, ReceptionistTenants).
public class SqlConnectionFactory : ISqlConnectionFactory
{
    private readonly LegacyConfig _c; public SqlConnectionFactory(LegacyConfig c) => _c = c;
    public bool IsConfigured => _c.HasSql;
    public SqlConnection Create() => new(_c.DefaultConnection
        ?? throw new InvalidOperationException("DefaultConnection is not configured."));
}
public class SqlAccountRepository : IMobileAccountRepository
{
    private readonly SqlConnectionFactory _sql;
    public SqlAccountRepository(SqlConnectionFactory sql) => _sql = sql;
    private const string Select = "SELECT TOP 1 u.Id,u.UserName,u.PasswordHash,d.UserEmail,d.UserIdCrm,d.UserName AS DetailName,d.UserSurname,d.UserPhone FROM dbo.AspNetUsers u LEFT JOIN dbo.AspNetUserDetails d ON d.UserId=u.Id WHERE ";
    private async Task<MobileUser?> QueryAsync(string where, string value)
    {
        await using var conn = _sql.Create(); await conn.OpenAsync();
        await using var cmd = new SqlCommand(Select + where, conn);
        cmd.Parameters.AddWithValue("@v", value);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return null;
        string? S(string n) => r[n] is DBNull ? null : r[n]?.ToString();
        return new MobileUser(S("Id")!, S("UserName")!, S("UserEmail"), "", S("UserIdCrm"))
            { PasswordHash = S("PasswordHash"), FirstName = S("DetailName"), LastName = S("UserSurname"), Phone = S("UserPhone") };
    }
    public Task<MobileUser?> FindByEmailAsync(string email) => QueryAsync("d.UserEmail=@v", email);
    public Task<MobileUser?> FindByUserNameAsync(string userName) => QueryAsync("u.UserName=@v", userName);
    public Task<MobileUser?> FindByIdAsync(string id) => QueryAsync("u.Id=@v", id);
    public Task<bool> CheckPasswordAsync(MobileUser user, string password) =>
        Task.FromResult(LegacyPasswordHasher.Verify(user.PasswordHash, password));
    public async Task<bool> EmailExistsAsync(string email) => await FindByEmailAsync(email) != null;
    public async Task<bool> PhoneExistsAsync(string phone)
    {
        await using var conn = _sql.Create(); await conn.OpenAsync();
        await using var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.AspNetUserDetails WHERE UserPhone=@v", conn);
        cmd.Parameters.AddWithValue("@v", phone);
        return (int)(await cmd.ExecuteScalarAsync())! > 0;
    }
    public async Task<MobileUser> CreateAsync(string login, string password, string? email, string? phone, string crmId)
    {
        var id = Guid.NewGuid().ToString();
        await using var conn = _sql.Create(); await conn.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
        try
        {
            await using (var cmd = new SqlCommand("INSERT INTO dbo.AspNetUsers(Id,UserName,PasswordHash,SecurityStamp,Discriminator) VALUES(@id,@u,@h,@s,'ApplicationUser')", conn, tx))
            { cmd.Parameters.AddWithValue("@id",id); cmd.Parameters.AddWithValue("@u",login);
              cmd.Parameters.AddWithValue("@h",LegacyPasswordHasher.Hash(password));
              cmd.Parameters.AddWithValue("@s",Guid.NewGuid().ToString()); await cmd.ExecuteNonQueryAsync(); }
            await using (var cmd = new SqlCommand("INSERT INTO dbo.AspNetUserDetails(UserId,UserIdCrm,UserEmail,UserPhone,UserName) VALUES(@id,@crm,@e,@p,@u)", conn, tx))
            { cmd.Parameters.AddWithValue("@id",id); cmd.Parameters.AddWithValue("@crm",crmId);
              cmd.Parameters.AddWithValue("@e",(object?)email ?? DBNull.Value);
              cmd.Parameters.AddWithValue("@p",(object?)phone ?? DBNull.Value);
              cmd.Parameters.AddWithValue("@u",login); await cmd.ExecuteNonQueryAsync(); }
            await tx.CommitAsync();
        } catch { await tx.RollbackAsync(); throw; }
        return new MobileUser(id, login, email, "", crmId);
    }
}
public class SqlTenantRepository : ITenantRepository
{
    private readonly SqlConnectionFactory _sql;
    public SqlTenantRepository(SqlConnectionFactory sql) => _sql = sql;
    public Tenant ProvisionOrGetByOwner(string ownerUserId)
    {
        using var conn = _sql.Create(); conn.Open();
        using (var cmd = new SqlCommand("SELECT TOP 1 TenantId,ApiKey,OwnerUserId FROM dbo.ReceptionistTenants WHERE OwnerUserId=@o ORDER BY CreatedAtUtc ASC", conn))
        { cmd.Parameters.AddWithValue("@o", ownerUserId); using var r = cmd.ExecuteReader();
          if (r.Read()) return new Tenant(r.GetString(0), r.GetString(1), r.GetString(2)); }
        var t = new Tenant(Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("N"), ownerUserId);
        using var ins = new SqlCommand("INSERT INTO dbo.ReceptionistTenants(TenantId,OwnerUserId,ApiKey,PlanId,MinutesUsed,MinutesLimit,PaymentFailed,CancelAtPeriodEnd) VALUES(@t,@o,@k,'free',0,0,0,0)", conn);
        ins.Parameters.AddWithValue("@t",t.TenantId); ins.Parameters.AddWithValue("@o",ownerUserId); ins.Parameters.AddWithValue("@k",t.ApiKey);
        ins.ExecuteNonQuery(); return t;
    }
    public bool Authorize(string tenantId, string? tenantApiKey)
    {
        if (string.IsNullOrEmpty(tenantApiKey)) return false;
        using var conn = _sql.Create(); conn.Open();
        using var cmd = new SqlCommand("SELECT ApiKey FROM dbo.ReceptionistTenants WHERE TenantId=@t", conn);
        cmd.Parameters.AddWithValue("@t", tenantId);
        var key = cmd.ExecuteScalar() as string;
        return key != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(tenantApiKey));
    }
}

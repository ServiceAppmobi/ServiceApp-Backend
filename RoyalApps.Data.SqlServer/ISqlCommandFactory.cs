using System.Data.SqlClient;

namespace RoyalApps.Data.SqlServer
{
    public interface ISqlCommandFactory
    {
        SqlCommand GetCommand();
    }
}
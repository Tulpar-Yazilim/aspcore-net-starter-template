using System;
using System.Linq;
using System.Threading.Tasks;
using DataAccess;
using Microsoft.EntityFrameworkCore;

namespace Business.Jobs;

/// <summary>Deletes sessions that nobody can use any more.</summary>
public class SessionCleanupJob(AppDbContext db)
{
    public Task ExecuteAsync() =>
        db.Sessions.IgnoreQueryFilters().Where(x => x.ExpiresAt < DateTime.UtcNow).ExecuteDeleteAsync();
}

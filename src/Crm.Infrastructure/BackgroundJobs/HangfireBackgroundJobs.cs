using System.Linq.Expressions;
using Crm.Application.Common.Jobs;
using Hangfire;

namespace Crm.Infrastructure.BackgroundJobs;

// IBackgroundJobs → Hangfire. Enqueue işi "hangfire.job" tablosuna yazar; bir worker (aynı veya başka süreç) alır.
public sealed class HangfireBackgroundJobs(IBackgroundJobClient client) : IBackgroundJobs
{
    public string Enqueue<TJob>(Expression<Func<TJob, Task>> job) => client.Enqueue(job);
}

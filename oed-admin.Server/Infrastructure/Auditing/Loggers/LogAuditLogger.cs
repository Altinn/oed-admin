namespace oed_admin.Server.Infrastructure.Auditing.Loggers;

public class LogAuditLogger(ILogger<LogAuditLogger> logger) : IAuditLogger
{
    public Task LogAsync(AuditLogRecord logRecord)
    {
        var estateIds = logRecord.Estates is not null 
            ? logRecord.Estates.Select(e => e.Id)
            : [];

        logger.LogWarning("### AUDIT LOG RECORD ###\n\tUser: [{UserId} | {UserName} | {UserRoles}] \n\tEstate(s): [{EstateId}] \n\tRequest: [{TraceIdentifier} | {Path} | {RequestPath} | {Query} | {Body}] \n\tResponse: [{StatusCode}]",
            logRecord.User.Id,
            logRecord.User.Name,
            string.Join(", ", logRecord.User.Roles),
            string.Join(",\n\t\t ", estateIds),
            logRecord.Request.TraceId,
            logRecord.Request.Path,
            // Values from the request are put on one line, so a client cannot forge log entries (cs/log-forging).
            logRecord.Request.RequestPath.ReplaceLineEndings(" "),
            logRecord.Request.QueryString.ReplaceLineEndings(" "),
            logRecord.Request.Body.ReplaceLineEndings(" "),
            logRecord.Response.StatusCode);

        return Task.CompletedTask;
    }
}
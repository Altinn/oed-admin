using oed_admin.Server.Infrastructure.Authz;

namespace oed_admin.Server.Features;

public static class Endpoints
{
    public static void MapFeatureEndpoints(this WebApplication app)
    {
        app.MapEstateEndpoints()
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        app.MapTaskEndpoints()
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        app.MapInstanceEndpoints()
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        app.MapMaintenanceEndpoints()
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        app.MapSuperadminEndpoints()
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        // The OED_M migration, driven through oed's admin endpoints (Altinn/oed#1923). Admin only, reads included:
        // only admins get the page. The copy route carries an instance id, not an estateId, so the audit middleware
        // records no estate for it; the instance id is in the logged path, and the endpoint logs it with the user.
        app.MapOedModelEndpoints()
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        app.MapGet("/api/secrets", SecretExpiry.GetSecrets.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        app.MapGet("/api/eventsubscriptions", EventSubscriptions.GetEventSubscriptions.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        app.MapDelete("/api/eventsubscriptions/{id:int}", EventSubscriptions.DeleteEventSubscription.Endpoint.Delete)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        app.MapPost("/api/estate/minimalsearch", Estate.MinimalSearch.Endpoint.Post)
            .RequireAuthorization(AuthorizationPolicies.AtLeastReadRole);

        app.MapGet("/api/districtcourts", DistrictCourts.GetDistrictCourts.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.AtLeastReadRole);

        // Aggregate estate-completion statistics, bucketed by the month the estate was opened.
        // Returns counts only - no estate ids, no personal data - so the audit middleware has
        // nothing to extract, which is correct here rather than an oversight.
        app.MapGet("/api/statistics/estatecompletion", Statistics.GetEstateCompletion.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        // Ongoing-estate backlog over time, bucketed by UTC day/week/month. Counts only - no estate
        // ids, no personal data - so the audit middleware has nothing to extract, which is correct
        // here rather than an oversight.
        app.MapGet("/api/statistics/estatebacklog", Statistics.GetEstateBacklog.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        // Estates created per UTC day. Counts only - no estate ids, no personal data - so the audit
        // middleware has nothing to extract, which is correct here rather than an oversight.
        app.MapGet("/api/statistics/estatecreated", Statistics.GetEstateCreated.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        // Lead times, probate deadlines and outcomes. All aggregates - counts and
        // durations, no estate ids, no personal data - so the audit middleware has nothing to
        // extract, which is correct here rather than an oversight.
        app.MapGet("/api/statistics/estateleadtimes", Statistics.GetEstateLeadTimes.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);
        app.MapGet("/api/statistics/probatedeadlines", Statistics.GetProbateDeadlines.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);
        app.MapGet("/api/statistics/estateoutcomes", Statistics.GetEstateOutcomes.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        // Share of private probates where an heir submitted through dd-private-probate. Counts only - no estate
        // ids, no personal data - so the audit middleware has nothing to extract, which is correct here rather
        // than an oversight.
        app.MapGet("/api/statistics/privateprobatedeclarations", Statistics.GetPrivateProbateDeclarations.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.RequireAdminRole);

        // Aggregated QA dashboard data (read from the oedqa "reports" blob container), rendered
        // natively by the React client. Requires sign-in: the data includes SonarQube security
        // hotspots with file and line, and App Service authentication no longer gates the app.
        app.MapGet("/api/qa", QaDashboard.Endpoint.Get)
            .RequireAuthorization(AuthorizationPolicies.AtLeastReadRole);
    }

    extension(WebApplication app)
    {
        public RouteGroupBuilder MapEstateEndpoints()
        {
            var group = app.MapGroup("/api/estate");

            group.MapGet("/{estateId:guid}", Estate.GetEstate.Endpoint.Get);
            group.MapPost("/search", Estate.Search.Endpoint.Post);
            group.MapPost("/opendeclarations", Estate.SearchOpenDeclarations.Endpoint.Post);
            group.MapGet("/{estateId:guid}/roleassignments", Estate.GetRoleAssignments.Endpoint.Get);
            group.MapGet("/{estateId:guid}/roleassignmentlog", Estate.GetRoleAssignmentLog.Endpoint.Get);
            group.MapGet("/{estateId:guid}/tasks", Estate.GetTasks.Endpoint.Get);
            group.MapGet("/{estateId:guid}/events", Estate.GetEvents.Endpoint.Get);
            group.MapGet("/{estateId:guid}/instance", Estate.GetInstance.Endpoint.Get);
            group.MapGet("/{estateId:guid}/probateinformation", Estate.GetProbateInformation.Endpoint.Get);
            group.MapGet("/{estateId:guid}/signeestatus", Estate.GetSigneeStatus.Endpoint.Get);
            group.MapGet("/{estateId:guid}/heirdeclaration/{heirPartyId:int}/{subApp}/{heirInstanceId:guid}", Estate.GetHeirDeclaration.Endpoint.Get);
            // estateId is not bound by the handler; it is in the route so AuditingLoggingMiddleware can log the estate.
#pragma warning disable ASP0018
            group.MapPost("/{estateId:guid}/daobject", Estate.GetDaObject.Endpoint.Post);
#pragma warning restore ASP0018
            group.MapPost("/{estateId:guid}/daobject/sync", Estate.SyncDaCase.Endpoint.Post);
            group.MapPost("/{estateId:guid}/superadmin", Estate.GrantSuperadmin.Endpoint.Post);
            group.MapDelete("/{estateId:guid}/superadmin", Estate.RevokeSuperadmin.Endpoint.Delete);
            group.MapGet("/{estateId:guid}/searchroles", Estate.SearchRoles.Endpoint.Get);
            group.MapGet("/{estateId:guid}/correspondences", Estate.GetCorrespondences.Endpoint.Get);
            return group;
        }

        public RouteGroupBuilder MapTaskEndpoints()
        {
            var group = app.MapGroup("/api/tasks");

            group.MapGet("/", Tasks.GetTasks.Endpoint.Get);
            group.MapPatch("/", Tasks.PatchTasks.Endpoint.Patch);
            group.MapPatch("/{taskId:guid}", Tasks.PatchTask.Endpoint.Patch);
            group.MapDelete("/", Tasks.DeleteTasks.Endpoint.Delete);
            group.MapDelete("/{taskId:guid}", Tasks.DeleteTask.Endpoint.Delete);

            return group;
        }

        public RouteGroupBuilder MapInstanceEndpoints()
        {
            var group = app.MapGroup("/api/instances");

            group.MapGet("/{instanceOwnerPartyId:int}/{instanceGuid:guid}", Instances.GetInstance.Endpoint.Get);
            group.MapGet("/{instanceOwnerPartyId:int}/{instanceGuid:guid}/data/{dataGuid:guid}", Instances.GetInstanceData.Endpoint.Get);

            return group;
        }

        public RouteGroupBuilder MapMaintenanceEndpoints()
        {
            var group = app.MapGroup("/api/maintenance");

            group.MapPost("/declarationpdfmigration", Maintenance.DeclarationPdfMigration.StartMigration.Endpoint.Post);
            group.MapDelete("/declarationpdfmigration", Maintenance.DeclarationPdfMigration.CancelMigration.Endpoint.Delete);
            group.MapGet("/declarationpdfmigration/progress", Maintenance.DeclarationPdfMigration.GetProgress.Endpoint.Get);
            group.MapGet("/estatecount/options", Maintenance.EstateCount.GetOptions.Endpoint.Get);
            group.MapPost("/estatecount", Maintenance.EstateCount.StartCount.Endpoint.Post);
            group.MapDelete("/estatecount", Maintenance.EstateCount.CancelCount.Endpoint.Delete);
            group.MapGet("/estatecount/progress", Maintenance.EstateCount.GetProgress.Endpoint.Get);

            return group;
        }

        public RouteGroupBuilder MapOedModelEndpoints()
        {
            var group = app.MapGroup("/api/maintenance/oedmodel");

            group.MapGet("/phase", Maintenance.OedModel.GetPhase.Endpoint.Get);
            group.MapPut("/phase", Maintenance.OedModel.SetPhase.Endpoint.Put);
            group.MapPost("/estates/{partyId:int}/{instanceGuid:guid}/copy", Maintenance.OedModel.CopyEstate.Endpoint.Post);
            // TT02 only, decided by oed (Altinn/oed#1905): soft-deletes an estate the migration can never copy.
            group.MapPost("/estates/{partyId:int}/{instanceGuid:guid}/soft-delete-orphan", Maintenance.OedModel.SoftDeleteOrphan.Endpoint.Post);

            // Sweep and verify runs (Altinn/oed#1902). No route carries an estateId: a run spans every estate, and the
            // items endpoint returns estate ids only as links. The audit log records the path and the user.
            group.MapPost("/runs", Maintenance.OedModel.Runs.StartRun.Endpoint.Post);
            group.MapGet("/runs/active", Maintenance.OedModel.Runs.GetActiveRun.Endpoint.Get);
            group.MapGet("/runs/latest-verify", Maintenance.OedModel.Runs.GetLatestVerifyRun.Endpoint.Get);
            group.MapGet("/runs/{runId:guid}", Maintenance.OedModel.Runs.GetRun.Endpoint.Get);
            group.MapGet("/runs/{runId:guid}/items", Maintenance.OedModel.Runs.GetRunItems.Endpoint.Get);
            group.MapPost("/runs/{runId:guid}/cancel", Maintenance.OedModel.Runs.CancelRun.Endpoint.Post);

            return group;
        }

        public RouteGroupBuilder MapSuperadminEndpoints()
        {
            var group = app.MapGroup("/api/superadmins");

            group.MapGet("/", Superadmin.GetSuperadmins.Endpoint.Get);
            group.MapDelete("/", Superadmin.RevokeSuperadmin.Endpoint.Delete);

            return group;
        }
    }
}

namespace Qualithm.Platform;

/// <summary>
/// The stable code on a <see cref="PlatformException"/>. The platform can add codes without a new
/// client version, so a code this version doesn't know reads as <see cref="Unknown"/>.
/// </summary>
public enum PlatformErrorCode
{
    /// <summary>A code this version doesn't know, or a request that got no response.</summary>
    Unknown = 0,

    /// <summary><c>bad_request</c>: The request is malformed.</summary>
    BadRequest,

    /// <summary><c>unauthorized</c>: The token is missing, invalid or expired.</summary>
    Unauthorized,

    /// <summary><c>forbidden</c>: The token can't do this.</summary>
    Forbidden,

    /// <summary><c>not_found</c>: The resource doesn't exist, or isn't visible to the token.</summary>
    NotFound,

    /// <summary><c>conflict</c>: The request conflicts with the resource's current state.</summary>
    Conflict,

    /// <summary><c>precondition_failed</c>: The resource changed since it was read.</summary>
    PreconditionFailed,

    /// <summary><c>unsupported_media_type</c>: The request body's content type isn't accepted.</summary>
    UnsupportedMediaType,

    /// <summary><c>unprocessable_entity</c>: The request is well formed but its values aren't valid.</summary>
    UnprocessableEntity,

    /// <summary><c>failed_dependency</c>: A resource the request depends on failed.</summary>
    FailedDependency,

    /// <summary><c>rate_limited</c>: Too many requests; retry later.</summary>
    RateLimited,

    /// <summary><c>internal_error</c>: The platform failed.</summary>
    InternalError,

    /// <summary><c>backend_unavailable</c>: A platform backend is unavailable; retry later.</summary>
    BackendUnavailable,

    /// <summary><c>last_owner</c>: The change would leave the team without an owner.</summary>
    LastOwner,

    /// <summary><c>role_too_high</c>: The role is above the caller's own.</summary>
    RoleTooHigh,

    /// <summary><c>email_in_use</c>: The email address is already in use.</summary>
    EmailInUse,

    /// <summary><c>otp_invalid</c>: The one-time code is wrong or expired.</summary>
    OtpInvalid,

    /// <summary><c>owns_team</c>: The account still owns a team.</summary>
    OwnsTeam,

    /// <summary><c>account_not_found</c>: No account has that address.</summary>
    AccountNotFound,

    /// <summary><c>already_member</c>: The account is already a member of the team.</summary>
    AlreadyMember,

    /// <summary><c>zone_closed</c>: The zone isn't open.</summary>
    ZoneClosed,

    /// <summary><c>zone_mismatch</c>: The resource is in a different zone.</summary>
    ZoneMismatch,

    /// <summary><c>plan_limit</c>: The team's plan limit is reached.</summary>
    PlanLimit,

    /// <summary><c>registered_limit</c>: The registered limit is reached.</summary>
    RegisteredLimit,

    /// <summary><c>name_taken</c>: The name is already in use.</summary>
    NameTaken,

    /// <summary><c>paid_plan_required</c>: The feature needs a paid plan.</summary>
    PaidPlanRequired,

    /// <summary><c>scope_not_empty</c>: The scope still holds resources.</summary>
    ScopeNotEmpty,

    /// <summary><c>idempotency_mismatch</c>: The idempotency key was reused with a different request.</summary>
    IdempotencyMismatch,

    /// <summary><c>idempotency_in_flight</c>: A request with the same idempotency key is still running.</summary>
    IdempotencyInFlight,

    /// <summary><c>invite_expired</c>: The invite's link has expired.</summary>
    InviteExpired,

    /// <summary><c>invite_email_mismatch</c>: The invite names another email address.</summary>
    InviteEmailMismatch,

    /// <summary><c>email_disposable</c>: The email address is from a disposable email provider.</summary>
    EmailDisposable,

    /// <summary><c>team_write_limited</c>: The team is sending too many writes; retry later.</summary>
    TeamWriteLimited,

    /// <summary><c>team_read_limited</c>: The team is sending too many reads; retry later.</summary>
    TeamReadLimited,

    /// <summary><c>invoice_billing_details_missing</c>: The invoice needs a billing name and address.</summary>
    InvoiceBillingDetailsMissing,

    /// <summary><c>invoice_unpaid</c>: The invoice is available once its order is paid.</summary>
    InvoiceUnpaid,

    /// <summary><c>method_not_allowed</c>: The path doesn't answer this HTTP method.</summary>
    MethodNotAllowed,

    /// <summary><c>not_acceptable</c>: The response can't be sent in a media type the request accepts.</summary>
    NotAcceptable,

    /// <summary><c>automation_limit</c>: The team already holds the most automations a zone allows.</summary>
    AutomationLimit,

    /// <summary><c>dashboard_limit</c>: The team already holds the most dashboards it can.</summary>
    DashboardLimit,

    /// <summary><c>human_required</c>: Only a signed-in person can do this, not a token.</summary>
    HumanRequired,

    /// <summary><c>token_role_too_low</c>: The token's role doesn't allow this.</summary>
    TokenRoleTooLow,

    /// <summary><c>scope_too_deep</c>: The scope would sit too many levels deep.</summary>
    ScopeTooDeep,

    /// <summary><c>scope_limit</c>: The team already holds the most scopes it can.</summary>
    ScopeLimit,

    /// <summary><c>payload_too_large</c>: The request body is too large.</summary>
    PayloadTooLarge,

    /// <summary><c>role_needs_plan</c>: The role isn't on the team's plan.</summary>
    RoleNeedsPlan,

    /// <summary><c>share_needs_plan</c>: Sharing a dashboard needs a plan that includes it.</summary>
    ShareNeedsPlan,

    /// <summary><c>share_not_found</c>: The share link doesn't exist or was revoked.</summary>
    ShareNotFound,

    /// <summary><c>share_streams_limited</c>: The share link has too many open streams; retry later.</summary>
    ShareStreamsLimited,

    /// <summary><c>zone_timeout</c>: The resource's zone didn't answer in time, and a write may have applied.</summary>
    ZoneTimeout,

    /// <summary><c>authority_kind_withdrawn</c>: New authorities of this kind can't be created.</summary>
    AuthorityKindWithdrawn,

    /// <summary><c>api_token_limit</c>: The account already holds the most API tokens it can.</summary>
    ApiTokenLimit,

    /// <summary><c>enrollment_limit</c>: The team already holds the most pending claim codes a zone allows.</summary>
    EnrollmentLimit,

    /// <summary><c>team_limit</c>: The account already holds the most free teams it can.</summary>
    TeamLimit,

    /// <summary><c>device_limit</c>: The team already holds the most devices its plan allows.</summary>
    DeviceLimit,

    /// <summary><c>route_not_found</c>: The API has no such route.</summary>
    RouteNotFound,

    /// <summary><c>outcome_unknown</c>: The request may have taken effect; check before sending it again.</summary>
    OutcomeUnknown,

    /// <summary><c>gone</c>: The resource is no longer available.</summary>
    Gone,

    /// <summary><c>authority_limit</c>: The team already holds the most active authorities it can.</summary>
    AuthorityLimit,

    /// <summary><c>event_streams_limited</c>: Too many event streams are open; close one or retry later.</summary>
    EventStreamsLimited,

    /// <summary><c>idempotency_reply_withheld</c>: The first response to this idempotency key carried a secret, which isn't kept.</summary>
    IdempotencyReplyWithheld,

    /// <summary><c>billing_shared</c>: The team's payment details also pay for another team.</summary>
    BillingShared,

    /// <summary><c>embed_needs_plan</c>: Embedding a dashboard in another site needs a plan that includes it.</summary>
    EmbedNeedsPlan,

    /// <summary><c>device_commands_limited</c>: The team has as many commands waiting as it can; retry once some are sent or expire.</summary>
    DeviceCommandsLimited,
}

/// <summary>Maps the envelope's wire code to <see cref="PlatformErrorCode"/>.</summary>
internal static class PlatformErrorCodes
{
    /// <summary>Decodes a wire code such as <c>not_found</c>.</summary>
    /// <param name="code">The envelope's <c>code</c>.</param>
    /// <returns>The matching code, or <see cref="PlatformErrorCode.Unknown"/> for one this version doesn't know.</returns>
    internal static PlatformErrorCode Parse(string? code) => code switch
    {
        "bad_request" => PlatformErrorCode.BadRequest,
        "unauthorized" => PlatformErrorCode.Unauthorized,
        "forbidden" => PlatformErrorCode.Forbidden,
        "not_found" => PlatformErrorCode.NotFound,
        "conflict" => PlatformErrorCode.Conflict,
        "precondition_failed" => PlatformErrorCode.PreconditionFailed,
        "unsupported_media_type" => PlatformErrorCode.UnsupportedMediaType,
        "unprocessable_entity" => PlatformErrorCode.UnprocessableEntity,
        "failed_dependency" => PlatformErrorCode.FailedDependency,
        "rate_limited" => PlatformErrorCode.RateLimited,
        "internal_error" => PlatformErrorCode.InternalError,
        "backend_unavailable" => PlatformErrorCode.BackendUnavailable,
        "last_owner" => PlatformErrorCode.LastOwner,
        "role_too_high" => PlatformErrorCode.RoleTooHigh,
        "email_in_use" => PlatformErrorCode.EmailInUse,
        "otp_invalid" => PlatformErrorCode.OtpInvalid,
        "owns_team" => PlatformErrorCode.OwnsTeam,
        "account_not_found" => PlatformErrorCode.AccountNotFound,
        "already_member" => PlatformErrorCode.AlreadyMember,
        "zone_closed" => PlatformErrorCode.ZoneClosed,
        "zone_mismatch" => PlatformErrorCode.ZoneMismatch,
        "plan_limit" => PlatformErrorCode.PlanLimit,
        "registered_limit" => PlatformErrorCode.RegisteredLimit,
        "name_taken" => PlatformErrorCode.NameTaken,
        "paid_plan_required" => PlatformErrorCode.PaidPlanRequired,
        "scope_not_empty" => PlatformErrorCode.ScopeNotEmpty,
        "idempotency_mismatch" => PlatformErrorCode.IdempotencyMismatch,
        "idempotency_in_flight" => PlatformErrorCode.IdempotencyInFlight,
        "invite_expired" => PlatformErrorCode.InviteExpired,
        "invite_email_mismatch" => PlatformErrorCode.InviteEmailMismatch,
        "email_disposable" => PlatformErrorCode.EmailDisposable,
        "team_write_limited" => PlatformErrorCode.TeamWriteLimited,
        "team_read_limited" => PlatformErrorCode.TeamReadLimited,
        "invoice_billing_details_missing" => PlatformErrorCode.InvoiceBillingDetailsMissing,
        "invoice_unpaid" => PlatformErrorCode.InvoiceUnpaid,
        "method_not_allowed" => PlatformErrorCode.MethodNotAllowed,
        "not_acceptable" => PlatformErrorCode.NotAcceptable,
        "automation_limit" => PlatformErrorCode.AutomationLimit,
        "dashboard_limit" => PlatformErrorCode.DashboardLimit,
        "human_required" => PlatformErrorCode.HumanRequired,
        "token_role_too_low" => PlatformErrorCode.TokenRoleTooLow,
        "scope_too_deep" => PlatformErrorCode.ScopeTooDeep,
        "scope_limit" => PlatformErrorCode.ScopeLimit,
        "payload_too_large" => PlatformErrorCode.PayloadTooLarge,
        "role_needs_plan" => PlatformErrorCode.RoleNeedsPlan,
        "share_needs_plan" => PlatformErrorCode.ShareNeedsPlan,
        "share_not_found" => PlatformErrorCode.ShareNotFound,
        "share_streams_limited" => PlatformErrorCode.ShareStreamsLimited,
        "zone_timeout" => PlatformErrorCode.ZoneTimeout,
        "authority_kind_withdrawn" => PlatformErrorCode.AuthorityKindWithdrawn,
        "api_token_limit" => PlatformErrorCode.ApiTokenLimit,
        "enrollment_limit" => PlatformErrorCode.EnrollmentLimit,
        "team_limit" => PlatformErrorCode.TeamLimit,
        "device_limit" => PlatformErrorCode.DeviceLimit,
        "route_not_found" => PlatformErrorCode.RouteNotFound,
        "outcome_unknown" => PlatformErrorCode.OutcomeUnknown,
        "gone" => PlatformErrorCode.Gone,
        "authority_limit" => PlatformErrorCode.AuthorityLimit,
        "event_streams_limited" => PlatformErrorCode.EventStreamsLimited,
        "idempotency_reply_withheld" => PlatformErrorCode.IdempotencyReplyWithheld,
        "billing_shared" => PlatformErrorCode.BillingShared,
        "embed_needs_plan" => PlatformErrorCode.EmbedNeedsPlan,
        "device_commands_limited" => PlatformErrorCode.DeviceCommandsLimited,
        _ => PlatformErrorCode.Unknown,
    };
}

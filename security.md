# Security Audit Findings

## Scope and limitations

This is a static review of the checked-in .NET MAUI client code and platform manifests. No live Supabase project, database policies, deployment configuration, dependency vulnerability scan, or runtime traffic was available. Backend authorization findings below therefore require confirmation against the deployed Supabase configuration.

## Findings

### P1 — Backend row-level security and authorization are not verifiable

**Status:** High-priority verification; an exploitable backend weakness is not confirmed from this repository alone.

The client accesses Supabase tables directly with the signed-in user's access token. It also applies lesson-plan ownership/lock checks in client code (`./Models/Lessons.cs`) and sets UI edit/delete availability from client-loaded profile data (`./Pages/LessonPlans.xaml.cs`). Client checks can be bypassed by a modified client or direct API calls. No SQL migrations or RLS policy definitions are present in the repository, so the server-side enforcement could not be validated.

**Recommendation:** Verify RLS is enabled and tested for every exposed table. Enforce ownership and admin-only operations in policies or trusted server-side functions; do not rely on disabled buttons or client-side role checks. Test anonymous, regular-user, owner, and admin access for reads, inserts, updates, and deletes, including `lesson_plans`, `users`, `drills`, `activities`, and `equipment_modifications`.

### P2 — Backend exception details are shown in user-facing screens

Several screens display raw exception messages or service responses, including lesson-plan load/save/delete and activity operations (`./Models/Lessons.cs`, `./Pages/LessonPlans.xaml.cs`, and `./Pages/ActivitiesPage.xaml.cs`). These messages can disclose backend, schema, or infrastructure details. The login and account-creation screen previously surfaced `exception.Message` directly; both now show generic user-facing messages instead.

**Recommendation:** Keep detailed exceptions in appropriately protected diagnostic logs and show generic, actionable messages in the UI. Review other screen-level exception handlers in addition to login.

### P2 — Android application backups are enabled

`./Platforms/Android/AndroidManifest.xml` sets `android:allowBackup="true"`. If authentication state or other sensitive app data is included in device backups, it may be exposed through backup extraction or restored to a less-trusted device. The Supabase SDK's storage behavior was not confirmed in this static review.

**Recommendation:** Determine whether the SDK persists session tokens or sensitive data in backup-eligible storage. Exclude sensitive data from backups or disable backups if the app does not need them, and verify behavior on supported Android versions.

## Positive observations

- The embedded Supabase credential is explicitly a **publishable** key, not a service-role key. Publishable keys are expected to be present in client applications; access control must come from correctly configured RLS.
- Supabase requests inspected in the client use HTTPS endpoints.

## Suggested verification before release

1. Inspect deployed RLS policies and run the authorization matrix described in the P1 finding against the live project.
2. Confirm which Supabase session data is persisted and whether Android backups include it.
3. Search remaining user-facing exception handlers and ensure they do not expose raw service responses.

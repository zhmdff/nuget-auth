# Important

## Decisions
- 2026-03-02T22:30:00Z | ant_google_oauth | Added Google OAuth support (v2.0.5+). Added SocialProvider and SocialProviderId to BaseAuthUser, implemented SocialLoginAsync in AuthService, and mapped Google login endpoints in AuthPackageExtensions.

## Globals
- BaseAuthUser: Added SocialProvider, SocialProviderId.
- AuthPackageOptions: Added GoogleOAuthOptions.

## Components
- AuthService: Implemented SocialLoginAsync.
- AuthPackageExtensions: Added MapAuthEndpoints extensions for Google.

# Important

## Decisions
- 2026-03-02T22:30:00Z | ant_google_oauth | Added Google OAuth support (v2.0.5+). Added SocialProvider and SocialProviderId to BaseAuthUser, implemented SocialLoginAsync in AuthService, and mapped Google login endpoints in AuthPackageExtensions.
- 2026-03-02T22:45:00Z | ant_npm_oauth_support | Updated NPM package types (User) and context (loginWithGoogle) to support Google OAuth. Fixed User.id type to string. Added GoogleLoginButton component. Updated NuGet UserDto.

## Globals
- BaseAuthUser / UserDto: Added SocialProvider, SocialProviderId.
- AuthPackageOptions: Added GoogleOAuthOptions.
- NPM User: Updated to include social fields; changed ID to string.

## Components
- AuthService: Implemented SocialLoginAsync.
- AuthPackageExtensions: Added MapAuthEndpoints extensions for Google.
- GoogleLoginButton (NPM): New reusable component for OAuth flow.

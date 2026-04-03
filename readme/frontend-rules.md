# Frontend Integration Rules

Integrating with **Zhmdff.Auth** requires following specific security patterns to ensure token safety and smooth user experience.

## 🍪 Token Management Strategy

The package uses a **Split-Token approach** by default:
1.  **Access Token**: Returned in the JSON body (`accessToken`). Store this in **Memory** (e.g., a React Context or a variable in your auth service) — **NEVER** in LocalStorage.
2.  **Refresh Token**: Set as an **HttpOnly, Secure, SameSite=Strict** cookie (`auth_refresh`). This prevents XSS from stealing the session.

### Automatic Refresh
Your frontend should attempt to refresh the session on app load or when the Access Token expires. This is typically done in an Axios interceptor or a similar mechanism.

```javascript
// On app startup / AuthProvider mount
const initAuth = async () => {
    try {
        const res = await fetch('/auth/refresh', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
        });
        if (res.ok) {
            const { accessToken, user } = await res.json();
            setToken(accessToken);
            setUser(user);
        }
    } catch (error) {
        // Handle network errors or cases where the backend is down
    }
};
```

## 🔄 Authentication Flows

### 1. The "Silent" Login
Always try `/auth/refresh` first. If it succeeds, the user is already logged in (via cookie). If it fails, show the login page.

### 2. Handling 401 Unauthorized
When an API call fails with a `401 Unauthorized` status, you should trigger the refresh flow. If the refresh also fails (e.g., the refresh token has expired or been revoked), you should redirect the user to the login page.

### 3. Google OAuth Flow (v3.2.0+)
-   **Initiate**: Link or redirect to `GET /auth/google?returnUrl=...`
-   **Completion**: The backend will redirect back to your `returnUrl`. Your app should then call `/auth/refresh` to get the actual `accessToken`.
-   **Note**: The internal callback URL has changed to `/auth/google/callback`.

### 4. Two-Factor Authentication (TOTP)
If a user has 2FA enabled, the standard login flow changes:
1.  `POST /auth/login` returns `{ "success": true, "requiresTwoFactor": true }` without tokens.
2.  The frontend must prompt for a 6-digit TOTP code.
3.  Call `POST /auth/mfa/verify` with `{ "userId": "...", "code": "..." }` to receive the final tokens.

## 🧹 Session Cleanup (v3.2.0+)
When using the `@zhmdff/auth-react` package, you can provide an `onLogout` callback to the `AuthProvider`. This is automatically triggered when a session ends (manual logout or refresh failure), allowing you to clear local caches like Apollo or TanStack Query.

## 🛡 Security Best Practices

-   **Anti-CSRF**: The `auth_refresh` cookie is set to `SameSite=Strict` by default, which provides strong protection against Cross-Site Request Forgery (CSRF) attacks.
-   **No Sensitive Logging**: Never log the `accessToken` or `refreshToken` to the console in production environments.
-   **Soft Deletion**: When users are "deleted" in the admin panel, they are soft-deleted. The frontend should treat them as non-existent, as they will be unable to log in.

## 🎭 Role Handling (v3.0.0+)
The package consolidates role handling into a unified list.
-   **User Roles**: Available as `user.roles` (an array of strings).
-   **JWT Integration**: Roles are included as standard `role` claims in the JWT. You can use a library like `jwt-decode` to extract them for client-side permission checks, but always verify permissions on the backend.

# Frontend Integration Rules

Integrating with **Zhmdff.Auth** requires following specific security patterns to ensure token safety and smooth user experience.

## 🍪 Token Management Strategy

The package uses a **Split-Token approach** by default:
1.  **Access Token**: Returned in the JSON body (`accessToken`). Store this in **Memory** (Auth Context) — **NEVER** in LocalStorage if possible.
2.  **Refresh Token**: Set as an **HttpOnly, Secure, SameSite=Strict** cookie (`auth_refresh`). This prevents XSS from stealing the session.

### Automatic Refresh
Your frontend should attempt to refresh the session on app load or when the Access Token expires:
```javascript
// On app startup / AuthProvider mount
const initAuth = async () => {
    const res = await fetch('/auth/refresh', { method: 'POST' });
    if (res.ok) {
        const { accessToken, user } = await res.json();
        setToken(accessToken);
        setUser(user);
    }
};
```

## 🔄 Authentication Flows

### 1. The "Silent" Login
Always try `/auth/refresh` first. If it succeeds, the user is already logged in (via cookie). If it fails, show the login page.

### 2. Handling 401 Unauthorized
When an API call fails with `401`, trigger the refresh flow. If refresh also fails, redirect to `/login`.

### 3. Google OAuth Flow
-   **Initiate**: Link or redirect to `GET /auth/google?returnUrl=...`
-   **Completion**: The backend will redirect back to your `returnUrl`. Your app should then call `/auth/refresh` to get the actual `accessToken`.
-   **Fallback**: If `returnUrl` is missing or invalid, the backend will redirect to the root of `AUTH_FRONTEND_URL` (configured via environment variables), or `/` if not set.

## 🛡 Security Best Practices

-   **Anti-CSRF**: The `auth_refresh` cookie is set to `SameSite=Strict` by default, protecting against standard CSRF.
-   **No Sensitive Logging**: Never log the `accessToken` or `refreshToken` to the console.
-   **Soft Deletion**: When users are "deleted" in the admin panel, the frontend should treat them as non-existent (they will be unable to log in).

## 🎭 Role Handling (v2.1.0+)
The package supports both single-role and multi-role configurations.
-   **Primary Role**: Always available as `user.role` (string).
-   **All Roles**: Available as `user.roles` (array of strings).
The frontend should decode the JWT (ground truth) and merge it with the user data provided by the API.

## 🧩 TypeScript Integration
If using the companion NPM package `@zhmdff/auth-react`:
-   `User` interface includes both `role: string` and `roles: string[]`.
-   `AuthContext` handles automatic role synchronization and token decoding.

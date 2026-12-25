package com.example.bubutracker.feature.auth

import com.auth0.android.Auth0
import com.auth0.android.authentication.AuthenticationAPIClient
import com.auth0.android.authentication.AuthenticationException
import com.example.bubutracker.core.network.RefreshedTokens
import com.example.bubutracker.core.network.TokenRefresher
import java.io.IOException

/** Blocking refresh for OkHttp's synchronous Authenticator. */
class Auth0TokenRefresher(
    clientId: String = BuildConfig.AUTH0_CLIENT_ID,
    domain: String = BuildConfig.AUTH0_DOMAIN,
) : TokenRefresher {
    private val client = AuthenticationAPIClient(Auth0.getInstance(clientId, domain))

    override fun refresh(refreshToken: String): RefreshedTokens? =
        try {
            val credentials = client.renewAuth(refreshToken).execute()
            RefreshedTokens(credentials.accessToken, credentials.refreshToken)
        } catch (e: AuthenticationException) {
            if (e.isNetworkError || e.statusCode == HTTP_TOO_MANY_REQUESTS || e.statusCode >= HTTP_SERVER_ERROR) {
                throw IOException("Token refresh failed", e)
            }
            null
        }

    private companion object {
        const val HTTP_TOO_MANY_REQUESTS = 429
        const val HTTP_SERVER_ERROR = 500
    }
}

package com.example.bubutracker.core.network

import okhttp3.Authenticator
import okhttp3.Request
import okhttp3.Response
import okhttp3.Route
import java.io.IOException

/** [refreshToken] is set when the server rotated it; the old one stops working then. */
data class RefreshedTokens(val accessToken: String, val refreshToken: String? = null)

/**
 * Blocking refresh — OkHttp invokes Authenticator synchronously on the 401 thread.
 * Null means the session is over; an [IOException] that the refresh could not be tried (no
 * network, Auth0 down), which fails the request but keeps the user logged in.
 */
fun interface TokenRefresher {
    @Throws(IOException::class)
    fun refresh(refreshToken: String): RefreshedTokens?
}

class SessionAuthenticator(
    private val getAccessToken: () -> String? = { null },
    private val getRefreshToken: () -> String?,
    private val tokenRefresher: TokenRefresher,
    private val onTokenRefreshed: (RefreshedTokens) -> Unit,
    private val onSessionExpired: () -> Unit,
) : Authenticator {
    // OkHttp can invoke authenticate() concurrently from multiple dispatcher
    // threads (e.g. a location push and a tracked-locations poll both hitting a
    // 401 around the same time). Without this lock both would race to refresh;
    // with refresh-token rotation the loser's request would rotate an
    // already-consumed refresh token and force a spurious logout even though
    // the session was fine.
    private val refreshLock = Any()

    @Throws(IOException::class)
    override fun authenticate(route: Route?, response: Response): Request? {
        if (priorResponseCount(response) >= MAX_ATTEMPTS) {
            // Stop after one refresh+retry to avoid an auth loop.
            onSessionExpired()
            return null
        }

        synchronized(refreshLock) {
            val failedToken = response.request.header("Authorization")?.removePrefix("Bearer ")
            val currentToken = getAccessToken()
            if (!currentToken.isNullOrBlank() && currentToken != failedToken) {
                // Another thread already refreshed while we were waiting for the
                // lock - reuse its result instead of refreshing a second time.
                return response.request.newBuilder()
                    .header("Authorization", "Bearer $currentToken")
                    .build()
            }

            val refreshToken = getRefreshToken()
            if (refreshToken.isNullOrBlank()) {
                onSessionExpired()
                return null
            }

            val refreshed = tokenRefresher.refresh(refreshToken)
            if (refreshed == null || refreshed.accessToken.isBlank()) {
                onSessionExpired()
                return null
            }

            onTokenRefreshed(refreshed)
            return response.request.newBuilder()
                .header("Authorization", "Bearer ${refreshed.accessToken}")
                .build()
        }
    }

    private fun priorResponseCount(response: Response): Int {
        var count = 1
        var prior = response.priorResponse
        while (prior != null) {
            count++
            prior = prior.priorResponse
        }
        return count
    }

    private companion object {
        const val MAX_ATTEMPTS = 2
    }
}

import type { Request } from 'express';
import { auth } from 'express-oauth2-jwt-bearer';

const { AUTH0_ISSUER_BASE_URL, AUTH0_AUDIENCE } = process.env;
if (!AUTH0_ISSUER_BASE_URL || !AUTH0_AUDIENCE) {
    throw new Error('AUTH0_ISSUER_BASE_URL and AUTH0_AUDIENCE have to be set, see .env.example.');
}

/** Lets through only requests with a valid access token from Auth0. */
export const requireLogin = auth({
    issuerBaseURL: AUTH0_ISSUER_BASE_URL,
    audience: AUTH0_AUDIENCE,
    tokenSigningAlg: 'RS256',
});

/** The verified identity of the caller. Use only behind requireLogin. */
export const callerSub = (req: Request): string => {
    const sub = req.auth?.payload.sub;
    if (!sub) {
        throw new Error('The route is not behind requireLogin.');
    }
    return sub;
};

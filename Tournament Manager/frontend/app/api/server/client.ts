import axios from "axios";
import { AccessTokenError, getAccessToken } from "@auth0/nextjs-auth0";

/** Only used on the server: the browser talks to the API through the server actions next to this file. */
export const api = axios.create({ baseURL: process.env.API_URL ?? "http://localhost:8080" });

/** The backend takes the identity of the user only from this token. */
export const asCurrentUser = async () => {
    const { accessToken } = await getAccessToken();
    return { headers: { Authorization: `Bearer ${accessToken}` } };
};

/** Ids from Auth0 contain "|" and come either raw (session) or already encoded (page params). */
export const encodeId = (id: string) => encodeURIComponent(decodeURIComponent(id));

export const statusOf = (error: unknown): number =>
        error instanceof AccessTokenError ? 401 :
        (axios.isAxiosError(error) && error.response?.status) || 500;

export const messageOf = (error: unknown): string => {
    if (error instanceof AccessTokenError) {
        return "Your login has expired, please log in again.";
    }
    const data = axios.isAxiosError(error) ? error.response?.data : undefined;
    return data?.message ?? data?.error ?? (typeof data === "string" ? data : "The server ran into an issue");
};

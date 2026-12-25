import axios from "axios";

/** Only used on the server: the browser talks to the API through the server actions next to this file. */
export const api = axios.create({ baseURL: process.env.API_URL ?? "http://localhost:8080" });

/** Ids from Auth0 contain "|" and come either raw (session) or already encoded (page params). */
export const encodeId = (id: string) => encodeURIComponent(decodeURIComponent(id));

export const statusOf = (error: unknown): number =>
        (axios.isAxiosError(error) && error.response?.status) || 500;

export const messageOf = (error: unknown): string => {
    const data = axios.isAxiosError(error) ? error.response?.data : undefined;
    return data?.message ?? data?.error ?? (typeof data === "string" ? data : "The server ran into an issue");
};

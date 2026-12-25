"use server"

import { getSession } from "@auth0/nextjs-auth0";
import { api, asCurrentUser, encodeId, messageOf, statusOf } from "@/app/api/server/client";
import { UserData } from "@/app/api/server/types";

export async function fetchUser(id: string | undefined): Promise<UserData | null> {
    if (!id) {
        return null;
    }

    try {
        const response = await api.get<UserData>(`/user/${encodeId(id)}`);
        return response.data;
    } catch (error) {
        if (statusOf(error) !== 404) {
            console.error("Loading the user failed:", messageOf(error));
        }
        return null;
    }
}


/** Returns the logged in user and creates their account on the first visit. */
export async function fetchOrCreateCurrentUser(): Promise<UserData | null> {
    const session = await getSession();
    if (!session) {
        return null;
    }

    const { sub, nickname, name, email } = session.user;
    const existing = await fetchUser(sub);
    if (existing) {
        return existing;
    }

    try {
        const response = await api.post<UserData>("/user", { nickname: nickname ?? name ?? "Player", email },
                await asCurrentUser());
        return response.data;
    } catch (error) {
        console.error("Creating the user failed:", messageOf(error));
        return null;
    }
}


/** Changes the profile of the logged in user. Returns an error message, or null on success. */
export async function patchCurrentUser(formData: FormData): Promise<string | null> {
    const session = await getSession();
    if (!session) {
        return "You need to be logged in.";
    }

    try {
        await api.patch(`/user/${encodeId(session.user.sub)}`, {
            nickname: formData.get("nickname"),
            description: formData.get("description"),
        }, await asCurrentUser());
        return null;
    } catch (error) {
        return messageOf(error);
    }
}


export async function followTournament(tournamentId: string): Promise<boolean> {
    const session = await getSession();
    if (!session) {
        return false;
    }

    try {
        await api.patch(`/user/follow/${encodeId(session.user.sub)}`, { id: tournamentId },
                await asCurrentUser());
        return true;
    } catch (error) {
        console.error("Following the tournament failed:", messageOf(error));
        return false;
    }
}

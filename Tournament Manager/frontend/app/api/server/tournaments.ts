"use server"

import { getSession } from "@auth0/nextjs-auth0";
import { api, messageOf, statusOf } from "@/app/api/server/client";
import { InviteLink, TournamentCreateData, TournamentData } from "@/app/api/server/types";

const PAGE_SIZE = 100;

/** Returns an error message, or null when the tournament was created. */
export async function createTournament(formData: TournamentCreateData): Promise<string | null> {
    const session = await getSession();
    if (!session) {
        return "You need to be logged in.";
    }

    try {
        await api.post("/tournament", { ...formData, adminSub: session.user.sub });
        return null;
    } catch (error) {
        return messageOf(error);
    }
}


export async function fetchTournament(id: string): Promise<TournamentData | null> {
    try {
        const response = await api.get<TournamentData>(`/tournament/${id}`);
        return response.data;
    } catch (error) {
        console.error("Loading the tournament failed:", messageOf(error));
        return null;
    }
}


export async function fetchAllTournaments(): Promise<TournamentData[]> {
    const tournaments: TournamentData[] = [];
    try {
        for (let page = 1, totalPages = 1; page <= totalPages; page++) {
            const { data } = await api.get("/tournament", { params: { page, limit: PAGE_SIZE } });
            tournaments.push(...data.items);
            totalPages = data.pagination.totalPages;
        }
    } catch (error) {
        console.error("Loading the tournaments failed:", messageOf(error));
    }
    return tournaments;
}


export async function createInvite(id: string): Promise<InviteLink | null> {
    const session = await getSession();
    if (!session) {
        return null;
    }

    try {
        const response = await api.post<InviteLink>(`/tournament/invite/${id}`, { adminSub: session.user.sub });
        return { inviteId: response.data.inviteId };
    } catch (error) {
        console.error("Creating the invite failed:", messageOf(error));
        return null;
    }
}


/** Adds the logged in user to the tournament and returns the HTTP status. */
export async function joinTournament(inviteId: string): Promise<number> {
    const session = await getSession();
    if (!session) {
        return 401;
    }

    try {
        const response = await api.patch(`/tournament/join/${inviteId}`, { userSub: session.user.sub });
        return response.status;
    } catch (error) {
        return statusOf(error);
    }
}

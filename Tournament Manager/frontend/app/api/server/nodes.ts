"use server"

import { getSession } from "@auth0/nextjs-auth0";
import { api, asCurrentUser, messageOf } from "@/app/api/server/client";

/** Returns an error message, or null when the winner was saved. */
export async function advanceNode(nodeId: string, winnerSub: string): Promise<string | null> {
    const session = await getSession();
    if (!session) {
        return "You need to be logged in.";
    }

    try {
        await api.patch(`/nodes/${nodeId}`, { id: winnerSub }, await asCurrentUser());
        return null;
    } catch (error) {
        return messageOf(error);
    }
}

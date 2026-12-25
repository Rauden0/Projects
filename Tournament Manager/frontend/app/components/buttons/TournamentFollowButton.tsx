"use client"

import { Button } from "@nextui-org/button";
import React, { useState } from "react";
import { followTournament } from "@/app/api/server/user";

interface TournamentFollowButtonProps {
    tournamentId: string
    initiallyFollowing: boolean
}


export function TournamentFollowButton({ tournamentId, initiallyFollowing }: TournamentFollowButtonProps) {
    const [following, setFollowing] = useState(initiallyFollowing)

    if (following) {
        return (
                <Button color={"success"}>
                    You follow this tournament!
                </Button>
        )
    }

    return (
            <Button color={"primary"} onClick={async () => setFollowing(await followTournament(tournamentId))}>
                Follow this Tournament
            </Button>
    )
}

"use client"

import { Popover, PopoverContent, PopoverTrigger } from "@nextui-org/popover";
import { Button } from "@nextui-org/button";
import { Snippet } from "@nextui-org/snippet";
import React, { useState } from "react";
import { createInvite } from "@/app/api/server/tournaments";

interface TournamentInviteLinkProps {
    id: string
}


export function TournamentInviteLink({ id }: TournamentInviteLinkProps) {
    const [link, setLink] = useState<string | null>(null)
    const [isLoading, setIsLoading] = useState(false)

    const generateInvite = async () => {
        setIsLoading(true);
        const invite = await createInvite(id);
        setLink(invite && `${window.location.origin}/tournaments/join/${invite.inviteId}`);
        setIsLoading(false);
    }

    return (
            <Popover placement="bottom">
                <PopoverTrigger>
                    <Button size={"lg"} color={"warning"} onClick={generateInvite}>Generate Invite</Button>
                </PopoverTrigger>
                <PopoverContent>
                    {isLoading && <p>Creating the invite…</p>}
                    {!isLoading && !link && <p>The invite could not be created.</p>}
                    {!isLoading && link &&
                            <Snippet symbol="" variant="bordered" color={"warning"}>
                                {link}
                            </Snippet>
                    }
                </PopoverContent>
            </Popover>
    )
}

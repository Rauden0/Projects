"use client"

import { joinTournament } from "@/app/api/server/tournaments";
import { Button } from "@nextui-org/button";
import React, { useState } from "react";

export interface JoinButtonProps {
    inviteId: string;
}


export function JoinButton({ inviteId }: JoinButtonProps) {
    const [text, setText] = useState("Error")
    const [disabled, setDisabled] = useState(false);
    const [error, setError] = useState(false);


    const handleClick = async () => {
        const status = await joinTournament(inviteId)

        if (status !== 200) {
            setError(true)
            switch (status) {
                case 420:
                    setText("Tournament is at full capacity");
                    break;
                case 421:
                    setText("Invite has expired");
                    break;
                case 422:
                    setText("You are already attending the tournament");
                    break;
                case 404:
                    setText("This link is not associated with any tournament");
                    break;
                case 401:
                    setText("You need to be logged in");
                    break;
                default:
                    setText("The Server ran into an issue");
                    break;
            }
        }

        setDisabled(true);
    }

    return (

            <>
                {!disabled && !error &&
                        <Button size={"lg"} onClick={handleClick}>
                            Join tournament
                        </Button>
                }
                {disabled && !error &&
                        <Button size={"lg"} disabled color={"success"}>
                            You have joined the tournament!
                        </Button>
                }
                {disabled && error &&
                        <Button size={"lg"} disabled color={"danger"}>
                            {text}
                        </Button>
                }
            </>

    )
}

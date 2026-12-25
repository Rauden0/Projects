"use client"

import { usePathname } from "next/navigation";
import { Popover, PopoverContent, PopoverTrigger } from "@nextui-org/popover";
import { Button } from "@nextui-org/button";
import { Snippet } from "@nextui-org/snippet";
import React, { useEffect, useState } from "react";

export function TournamentLink() {
    const pathname = usePathname()
    const [origin, setOrigin] = useState("")

    useEffect(() => setOrigin(window.location.origin), [])

    return (
            <Popover placement="bottom">
                <PopoverTrigger>
                    <Button size={"lg"}>Spectate Link</Button>
                </PopoverTrigger>
                <PopoverContent>
                    <Snippet symbol="" variant="bordered">{origin + pathname}</Snippet>
                </PopoverContent>
            </Popover>
    )
}

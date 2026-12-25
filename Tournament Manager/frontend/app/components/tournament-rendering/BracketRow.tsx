import Bracket from "@/app/components/BracketData";

import { Node } from "@/app/api/server/types"

interface BracketRowProps {
    brackets: Node[]
    onClick: (teamId: string | undefined, team: string | undefined, nodeId: string) => void,
}


export function BracketRow({ brackets, onClick }: BracketRowProps) {

    return (
            <div className={"flex flex-col justify-around gap-12"}>
                {brackets.map((bracket) => (
                        <div key={bracket.id}>
                            <Bracket bracket={bracket} onClick={onClick}/>
                        </div>
                ))}
            </div>
    )
}

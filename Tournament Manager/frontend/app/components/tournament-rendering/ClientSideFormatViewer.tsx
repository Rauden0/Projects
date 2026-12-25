"use client";

import { Node } from "@/app/api/server/types";
import React, { useMemo, useState } from "react";
import { BracketRow } from "@/app/components/tournament-rendering/BracketRow";
import { LinesRow } from "@/app/components/tournament-rendering/LinesRow";
import { advanceNode } from "@/app/api/server/nodes";
import { fetchTournament } from "@/app/api/server/tournaments";

interface FormatViewerProps {
    initialNodes: Node[];
    isAdmin: boolean;
}


/** Rounds of the bracket from the first one to the final. */
function nodesToRounds(nodes: Node[]): Node[][] {
    const rounds = new Map<number, Node[]>();
    nodes.forEach(node => rounds.set(node.depth, [...(rounds.get(node.depth) ?? []), node]));
    return Array.from(rounds.entries())
            .sort(([depthA], [depthB]) => depthB - depthA)
            .map(([, round]) => round);
}


export function ClientSideFormatViewer({ initialNodes, isAdmin }: FormatViewerProps) {
    const [nodes, setNodes] = useState<Node[]>(initialNodes);
    const [error, setError] = useState<string | null>(null);

    const isBracket = nodes.length === 1 || nodes.some(node => node.successorId);
    const rounds = useMemo(() => nodesToRounds(nodes), [nodes]);

    const decideMatch = async (winnerSub: string | undefined, _: string | undefined, id: string) => {
        const match = nodes.find(node => node.id === id);
        if (!isAdmin || !winnerSub || !match || match.finished || match.users.length !== 2) return;

        setError(await advanceNode(id, winnerSub));
        const tournament = await fetchTournament(match.tournamentId);
        if (tournament) {
            setNodes(tournament.tournamentNodes);
        }
    };

    return (
            <>
                {error && <p className={"text-danger px-6"}>{error}</p>}
                {!isBracket &&
                        <div className="grid grid-cols-1 md:grid-cols-3 gap-6 px-6">
                            {nodes.map(node => (
                                    <BracketRow key={node.id} brackets={[node]} onClick={decideMatch}/>
                            ))}
                        </div>
                }
                {isBracket &&
                        <div className="flex flex-row px-6">
                            {rounds.map((round, index) => (
                                    <React.Fragment key={round[0].depth}>
                                        <BracketRow brackets={round} onClick={decideMatch}/>
                                        {index < rounds.length - 1 &&
                                                <LinesRow capacity={rounds[0].length} nodeCount={round.length}/>
                                        }
                                    </React.Fragment>
                            ))}
                        </div>
                }
            </>
    );
}

import { ObjectId } from 'mongodb';
import { Prisma } from '@prisma/client';

type NewNode = Prisma.NodeCreateManyInput & { id: string };

const newNode = (tournamentId: string, tag: string, depth: number): NewNode => ({
    id: new ObjectId().toHexString(),
    tournamentId,
    tag,
    depth,
    scoreA: 0,
    scoreB: 0,
    finished: false,
});

/**
 * Builds the whole bracket, level by level from the final (first item) to the first round.
 * The capacity has to be a power of two.
 */
export function buildSingleEliminationNodes(tournamentId: string, capacity: number): NewNode[] {
    const final = newNode(tournamentId, 'Final', 0);
    const nodes = [final];
    let level = [final];

    for (let depth = 1; level.length * 2 < capacity; depth++) {
        const nextLevel: NewNode[] = [];
        for (const parent of level) {
            const first = newNode(tournamentId, `Round ${depth}`, depth);
            const second = newNode(tournamentId, `Round ${depth}`, depth);
            first.successorId = parent.id;
            second.successorId = parent.id;
            parent.predecessorNodeUser1Id = first.id;
            parent.predecessorNodeUser2Id = second.id;
            nextLevel.push(first, second);
        }
        nodes.push(...nextLevel);
        level = nextLevel;
    }

    return nodes;
}

const roundRobinTag = (first: number, second: number) => `Match ${first} vs ${second}`;

/** Every player number (1..totalTeams) meets every other one exactly once. */
export function buildRoundRobinNodes(tournamentId: string, totalTeams: number): NewNode[] {
    const nodes: NewNode[] = [];
    for (let first = 1; first < totalTeams; first++) {
        for (let second = first + 1; second <= totalTeams; second++) {
            nodes.push(newNode(tournamentId, roundRobinTag(first, second), nodes.length));
        }
    }
    return nodes;
}

export function roundRobinTagsOfPlayer(player: number, totalTeams: number): string[] {
    const tags: string[] = [];
    for (let other = 1; other <= totalTeams; other++) {
        if (other !== player) {
            tags.push(roundRobinTag(Math.min(player, other), Math.max(player, other)));
        }
    }
    return tags;
}

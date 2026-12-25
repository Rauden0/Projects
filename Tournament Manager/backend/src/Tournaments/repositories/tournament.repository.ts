import { Prisma, Tournament } from '@prisma/client';
import { Result } from '@badrap/result';
import { ObjectId } from 'mongodb';
import prisma, { withTransaction } from '../../client';
import { TournamentError, TournamentErrorType } from './errors';
import { DbResult } from '../../types';
import { parsePaging } from '../../utils';
import {
    buildRoundRobinNodes,
    buildSingleEliminationNodes,
    roundRobinTagsOfPlayer,
} from "../../Node/generation/generation";
import { v4 as uuidv4 } from 'uuid';
import QueryString from "qs";

/** Everybody can read the tournaments, so the profiles in them do not contain e-mails. */
const publicProfile = { select: { id: true, sub: true, nickname: true } };

/** Only an admin gets the invite, everybody else would be able to join with it. */
const withoutInvite = <T extends Tournament>(tournament: T): T =>
    ({ ...tournament, inviteId: null, inviteIdCreationTime: null });

export interface TournamentData {
    capacity: number;
    title: string;
    startDate: string | Date;
    endDate: string | Date;
    format: string;
    description?: string;
    status?: string;
}

export type TournamentChanges = {
    [Field in 'title' | 'description' | 'startDate' | 'endDate']?: string | undefined;
};

function buildNodes(tournamentId: string, format: string, capacity: number) {
    switch (format) {
        case "RoundRobin Format":
            return buildRoundRobinNodes(tournamentId, capacity);
        case "Single Elimination":
            return buildSingleEliminationNodes(tournamentId, capacity);
        default:
            throw new Error("Unknown format");
    }
}

/** Keeps the meaning of our own errors and hides the details of all the others. */
function toFailure<T>(err: unknown, message: string): Result<T> {
    if (err instanceof TournamentError) {
        return Result.err<TournamentError, T>(err);
    }
    console.error(message, err);
    return Result.err<TournamentError, T>(new TournamentError(message, TournamentErrorType.DatabaseError));
}

async function requireAdmin(tx: Prisma.TransactionClient, tournamentId: string, adminSub: string) {
    const tournament = await tx.tournament.findUnique({
        where: { id: tournamentId },
        include: { adminUsers: true }
    });
    if (!tournament) {
        throw new TournamentError('Tournament not found.', TournamentErrorType.NotFound);
    }
    if (!tournament.adminUsers.some((admin) => admin.sub === adminSub)) {
        throw new TournamentError('Only an admin of the tournament can do this.', TournamentErrorType.Forbidden);
    }
}

export async function create(tournamentData: TournamentData, adminSub: string): DbResult<Tournament | null> {
    try {
        const admin = await findUser(adminSub);
        if (!admin) {
            throw new TournamentError('Error creating tournament. (User problem)', TournamentErrorType.NotFound);
        }

        const id = new ObjectId().toHexString();
        const nodes = buildNodes(id, tournamentData.format, tournamentData.capacity);

        const tournament = await withTransaction(async (tx) => {
            // The unique index on nodeId allows only one tournament without a root node, so it is set right away.
            await tx.tournament.create({
                data: {
                    ...tournamentData,
                    id,
                    nodeId: nodes[0]!.id,
                    adminUsers: { connect: { id: admin.id } },
                }
            });
            await tx.node.createMany({ data: nodes });

            return tx.tournament.findUnique({
                where: { id },
                include: {
                    rootNode: true,
                    adminUsers: publicProfile,
                    followers: publicProfile,
                    tournamentNodes: true,
                }
            });
        });

        return Result.ok(tournament);
    } catch (err) {
        return toFailure(err, 'Error creating tournament.');
    }
}

export async function readTournamentsPaged(query: QueryString.ParsedQs): Promise<DbResult<Tournament[]>> {
    try {
        const { page, limit } = parsePaging(query);

        const tournaments = await prisma.tournament.findMany({
            skip: (page - 1) * limit,
            take: limit,
        });

        return Result.ok(tournaments.map(withoutInvite));
    } catch (error) {
        return Result.err(new TournamentError('Error retrieving tournaments.', TournamentErrorType.DatabaseError));
    }
}

export async function getTotalTournamentsPages(query: QueryString.ParsedQs): Promise<DbResult<number>> {
    try {
        const totalTournaments = await prisma.tournament.count();
        return Result.ok(Math.ceil(totalTournaments / parsePaging(query).limit));
    } catch (error) {
        return Result.err(new TournamentError('Error calculating total tournament pages.', TournamentErrorType.DatabaseError));
    }
}

export async function update(
    tournamentId: string,
    adminSub: string,
    changes: TournamentChanges
): DbResult<Tournament | null> {
    try {
        const updatedTournament = await withTransaction(async (tx) => {
            await requireAdmin(tx, tournamentId, adminSub);
            const tournament = await tx.tournament.update({
                where: { id: tournamentId },
                data: {
                    ...(changes.title !== undefined && { title: changes.title }),
                    ...(changes.description !== undefined && { description: changes.description }),
                    ...(changes.startDate !== undefined && { startDate: changes.startDate }),
                    ...(changes.endDate !== undefined && { endDate: changes.endDate }),
                },
            });
            if (tournament.endDate < tournament.startDate) {
                throw new TournamentError('The tournament cannot end before it starts.', TournamentErrorType.Invalid);
            }
            return tournament;
        });
        return Result.ok(updatedTournament);
    } catch (err) {
        return toFailure(err, 'Error updating tournament.');
    }
}

export async function deleteTournamentById(tournamentId: string, adminSub: string): DbResult<Tournament | null> {
    try {
        const deletedTournament = await withTransaction(async (tx) => {
            await requireAdmin(tx, tournamentId, adminSub);

            // MongoDB does not clean up relations by itself.
            const nodes = await tx.node.findMany({ where: { tournamentId }, select: { id: true } });
            const nodeIds = new Set(nodes.map((node) => node.id));
            const players = await tx.user.findMany({
                where: { tournamentsParticipatedIds: { has: tournamentId } },
                select: { id: true, nodeIds: true }
            });
            for (const player of players) {
                await tx.user.update({
                    where: { id: player.id },
                    data: { nodeIds: { set: player.nodeIds.filter((id) => !nodeIds.has(id)) } }
                });
            }
            await tx.tournament.update({
                where: { id: tournamentId },
                data: { members: { set: [] }, followers: { set: [] }, adminUsers: { set: [] } }
            });

            const tournament = await tx.tournament.delete({ where: { id: tournamentId } });
            await tx.node.updateMany({
                where: { id: { in: [...nodeIds] } },
                data: { predecessorNodeUser1Id: null, predecessorNodeUser2Id: null }
            });
            await tx.node.deleteMany({ where: { id: { in: [...nodeIds] } } });
            return tournament;
        });
        return Result.ok(deletedTournament);
    } catch (err) {
        return toFailure(err, 'Error deleting tournament.');
    }
}

export async function readTournamentById(tournamentId: string): DbResult<Tournament | null> {
    try {
        const tournament = await prisma.tournament.findFirst({
            where: { id: tournamentId },
            include: {
                rootNode: true,
                adminUsers: publicProfile,
                followers: publicProfile,
                tournamentNodes: {
                    select: {
                        predecessorNodeUser2Id: true,
                        predecessorNodeUser1Id: true,
                        userIds: true,
                        scoreA: true,
                        scoreB: true,
                        tournamentId: true,
                        depth: true,
                        tag: true,
                        id: true,
                        successorId: true,
                        users: publicProfile,
                        finished: true,
                    }
                }
            },
        });

        if (!tournament) {
            throw new TournamentError('Tournament not found.', TournamentErrorType.NotFound);
        }

        return Result.ok(withoutInvite(tournament));
    } catch (err) {
        return toFailure(err, 'Error retrieving tournament.');
    }
}

export async function createTournamentInviteLink(
    tournamentId: string,
    adminSub: string
): DbResult<Tournament | null> {
    try {
        const updatedTournament = await withTransaction(async (tx) => {
            await requireAdmin(tx, tournamentId, adminSub);
            return tx.tournament.update({
                where: { id: tournamentId },
                data: {
                    inviteId: uuidv4(),
                    inviteIdCreationTime: new Date().toISOString(),
                },
            });
        });

        return Result.ok(updatedTournament);
    } catch (err) {
        return toFailure(err, 'Error creating invite link.');
    }
}

export async function connectUser(userSub: string, inviteId: string): DbResult<Tournament | null> {
    try {
        const user = await findUser(userSub);
        if (!user) {
            throw new TournamentError("User not found", TournamentErrorType.NotFound);
        }

        const tournament = await prisma.tournament.findFirst({ where: { inviteId } });
        if (!tournament) {
            throw new TournamentError("No such link was created", TournamentErrorType.NotFound);
        }

        if (!isInviteValid(tournament.inviteIdCreationTime)) {
            throw new TournamentError("The invite link is too old", TournamentErrorType.Timeout);
        }

        await addMemberToTournament(user.id, tournament.id);

        return await readTournamentById(tournament.id);
    } catch (err) {
        return toFailure(err, 'Error connecting user to tournament.');
    }
}

export async function findUser(userSub: string) {
    return prisma.user.findFirst({ where: { sub: userSub } });
}

export function isInviteValid(inviteCreationTime?: Date | null): boolean {
    if (inviteCreationTime == null) {
        return true;
    }
    const FIVE_MINUTES_IN_MS = 5 * 60 * 1000;
    return Date.now() - inviteCreationTime.getTime() <= FIVE_MINUTES_IN_MS;
}

/** Takes a free place in the tournament and puts the user into their first match (or all of them in round robin). */
export async function addMemberToTournament(userId: string, tournamentId: string) {
    await withTransaction(async (tx) => {
        const tournament = await tx.tournament.findUnique({ where: { id: tournamentId } });
        if (!tournament) {
            throw new TournamentError('Tournament not found.', TournamentErrorType.NotFound);
        }
        if (tournament.membersIds.includes(userId)) {
            throw new TournamentError("User is already a member of the tournament", TournamentErrorType.Duplicity);
        }
        if (tournament.membersIds.length >= tournament.capacity) {
            throw new TournamentError("Capacity has been reached", TournamentErrorType.Capacity);
        }

        // Written first, so that two users joining at once conflict here and cannot take the same place.
        await tx.tournament.update({
            where: { id: tournamentId },
            data: { members: { connect: { id: userId } } }
        });

        const playerNumber = tournament.membersIds.length + 1;
        for (const nodeId of await findNodesForPlayer(tx, tournament, playerNumber)) {
            await tx.node.update({
                where: { id: nodeId },
                data: { users: { connect: { id: userId } } }
            });
        }
    });
}

async function findNodesForPlayer(
    tx: Prisma.TransactionClient,
    tournament: Tournament,
    playerNumber: number
): Promise<string[]> {
    if (tournament.format === "RoundRobin Format") {
        const nodes = await tx.node.findMany({
            where: {
                tournamentId: tournament.id,
                tag: { in: roundRobinTagsOfPlayer(playerNumber, tournament.capacity) }
            }
        });
        return nodes.map((node) => node.id);
    }

    const nodes = await tx.node.findMany({ where: { tournamentId: tournament.id } });
    const freeNode = nodes.find((node) => !node.predecessorNodeUser1Id && node.userIds.length < 2);
    if (!freeNode) {
        throw new TournamentError("Capacity has been reached", TournamentErrorType.Capacity);
    }
    return [freeNode.id];
}

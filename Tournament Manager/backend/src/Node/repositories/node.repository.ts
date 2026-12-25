import { Node } from '@prisma/client';
import { Result } from '@badrap/result';
import prisma, { withTransaction } from '../../client';
import { NodeError, NodeErrorType } from './errors';
import { DbResult } from '../../types';

/** Records the winner of a match and moves them to the next one, if there is any. */
const advance = async (nodeId: string, userSub: string, adminSub: string): DbResult<Node | null> => {
    try {
        const updatedNode = await withTransaction(async (tx) => {
            const currentNode = await tx.node.findUnique({
                where: { id: nodeId },
                include: { users: true, TournamentForAll: { include: { adminUsers: true } } }
            });

            if (!currentNode) {
                throw new NodeError('Node not found.', NodeErrorType.NotFound);
            }
            if (!currentNode.TournamentForAll?.adminUsers.some((admin) => admin.sub === adminSub)) {
                throw new NodeError('Only an admin of the tournament can decide a match.', NodeErrorType.Forbidden);
            }
            if (currentNode.finished) {
                throw new NodeError('The match has already been decided.', NodeErrorType.Conflict);
            }
            if (currentNode.users.length !== 2) {
                throw new NodeError('They are not both users on this node.', NodeErrorType.Conflict);
            }

            const winnerIndex = currentNode.users.findIndex((user) => user.sub === userSub);
            const winner = currentNode.users[winnerIndex];
            if (!winner) {
                throw new NodeError('The user does not play this match.', NodeErrorType.Conflict);
            }

            if (currentNode.successorId) {
                await tx.node.update({
                    where: { id: currentNode.successorId },
                    data: { users: { connect: { id: winner.id } } }
                });
            }

            return tx.node.update({
                where: { id: nodeId },
                data: { scoreA: winnerIndex === 0 ? 1 : 0, scoreB: winnerIndex === 1 ? 1 : 0, finished: true }
            });
        });

        return Result.ok(updatedNode);
    } catch (err) {
        if (err instanceof NodeError) {
            return Result.err(err);
        }
        console.error('Error advancing node:', err);
        return Result.err(new NodeError('Error moving user to successor node.', NodeErrorType.DatabaseError));
    }
};

const readNodeById = async (nodeId: string): DbResult<Node | null> => {
    try {
        const node = await prisma.node.findUnique({
            where: { id: nodeId }
        });

        if (!node) {
            throw new NodeError('Node not found.', NodeErrorType.NotFound);
        }

        return Result.ok(node);
    } catch (err) {
        if (err instanceof NodeError) {
            return Result.err(err);
        }
        console.error('Error retrieving node by ID:', err);
        return Result.err(new NodeError('Error retrieving node.', NodeErrorType.DatabaseError));
    }
};

const readPaged = async (query: any): DbResult<Node[]> => {
    try {
        const { page = 1, limit = 10 } = query;
        const pageNumber = parseInt(page, 10) || 1;
        const pageSize = parseInt(limit, 10) || 10;

        const nodes = await prisma.node.findMany({
            skip: (pageNumber - 1) * pageSize,
            take: pageSize
        });

        return Result.ok(nodes);
    } catch (error) {
        console.error('Error retrieving paged nodes:', error);
        return Result.err(new NodeError('Error retrieving nodes.', NodeErrorType.DatabaseError));
    }
};

const getTotalPages = async (query: any): DbResult<number> => {
    try {
        const totalNodes = await prisma.node.count();
        const totalPages = Math.ceil(totalNodes / (parseInt(query.limit, 10) || 10));

        return Result.ok(totalPages);
    } catch (error) {
        console.error('Error calculating total pages:', error);
        return Result.err(new NodeError('Error calculating total pages.', NodeErrorType.DatabaseError));
    }
};

export {
    advance,
    readNodeById,
    readPaged,
    getTotalPages
};

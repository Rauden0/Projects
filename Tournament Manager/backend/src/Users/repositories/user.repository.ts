import { User } from '@prisma/client';
import { Result } from '@badrap/result';
import prisma, { withTransaction } from '../../client';
import { UserError, UserErrorType } from './errors';
import { DbResult } from '../../types';
import { parsePaging } from '../../utils';

export type PublicUser = Omit<User, 'email'>;

export interface UserData {
    nickname?: string | undefined,
    description?: string | undefined,
}

/** Everybody can read the profiles, so they do not contain the e-mail. */
const withoutEmail = <T extends { email: string | null }>({ email: _email, ...profile }: T) => profile;

async function isDuplicate(userSub: string) {
    return prisma.user.findFirst({
        where: { sub: userSub },
    });
}

const create = async (userData: User): DbResult<User | null> => {
    try {
        if (await isDuplicate(userData.sub)) {
            throw new UserError('User with the same Sub was found', UserErrorType.DatabaseError);
        }
        await prisma.user.create({
            data: userData,
        });
        return Result.ok<User | null, UserError>(userData);
    } catch (err: any) {
        if (err instanceof UserError) {
            return Result.err<UserError, User>(err);
        } else {
            return Result.err<UserError, User>(new UserError(err.message, UserErrorType.DatabaseError));
        }
    }
};

const update = async (userSub: string, userData:UserData): DbResult<User | null> => {
    try {
        const dataToUpdate = {
            ...(userData.nickname !== undefined && { nickname: userData.nickname }),
            ...(userData.description !== undefined && { description: userData.description }),
        };
        const updatedUser = await prisma.user.update({
            where: { sub: userSub },
            data: dataToUpdate,
        });
        return Result.ok<User | null, UserError>(updatedUser);
    } catch (err) {
        return Result.err<UserError, User | null>(new UserError('Error updating user.', UserErrorType.DatabaseError));
    }
};

const deleteUserById = async (userSub: string): DbResult<User | null> => {
    try {
        const deletedUser = await withTransaction(async (tx) => {
            // MongoDB does not clean up relations by itself.
            await tx.user.update({
                where: { sub: userSub },
                data: {
                    tournamentsManaged: { set: [] },
                    tournamentsFollowed: { set: [] },
                    tournamentsParticipatedIn: { set: [] },
                    MatchNodes: { set: [] },
                },
            });
            return tx.user.delete({ where: { sub: userSub } });
        });
        return Result.ok<User | null, UserError>(deletedUser);
    } catch (err) {
        return Result.err<UserError, User | null>(new UserError('Error deleting user.', UserErrorType.DatabaseError));
    }
};

const readUserById = async (userSub: string): DbResult<PublicUser | null> => {
    try {
        const user = await prisma.user.findUnique({
            where: { sub: userSub },
            include: {
                tournamentsFollowed: true,
                tournamentsManaged: true,
                tournamentsParticipatedIn: true,
            },
        });
        if (!user) {
            throw new UserError('User not found.', UserErrorType.NotFound);
        }
        return Result.ok(withoutEmail(user));
    } catch (err) {
        if (err instanceof UserError) {
            return Result.err(err);
        }
        return Result.err(new UserError('Error retrieving user.', UserErrorType.DatabaseError));
    }
};

const readPaged = async (query: any): DbResult<PublicUser[]> => {
    try {
        const { page, limit } = parsePaging(query);

        const users = await prisma.user.findMany({
            skip: (page - 1) * limit,
            take: limit,
        });
        return Result.ok(users.map(withoutEmail));
    } catch (error) {
        return Result.err(new UserError('Error retrieving users.', UserErrorType.DatabaseError));
    }
};

const getTotalPages = async (query: any): Promise<DbResult<number>> => {
    try {
        const totalUsers = await prisma.user.count();
        const totalPages = Math.ceil(totalUsers / parsePaging(query).limit);

        return Result.ok<number, UserError>(totalPages);
    } catch (error) {
        return Result.err<UserError, number>(new UserError('Error calculating total pages.', UserErrorType.DatabaseError));
    }
};

const follow = async (userSub: string, tournamentId: string): DbResult<User | null> => {
    try {
        await prisma.tournament.update({
            where: { id: tournamentId },
            data: { followers: { connect: { sub: userSub } } },
        });
        const updatedUser = await prisma.user.findFirst({
            where: { sub: userSub },
            include: {
                tournamentsFollowed: true,
                tournamentsManaged: true,
                tournamentsParticipatedIn: true,
            },
        });
        return Result.ok<User | null, UserError>(updatedUser);
    } catch (err) {
        return Result.err<UserError, User | null>(new UserError('Error updating user.', UserErrorType.DatabaseError));
    }
};

export {
    create,
    update,
    deleteUserById,
    readUserById,
    readPaged,
    getTotalPages,
    follow
};

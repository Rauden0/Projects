import { Request, Response } from 'express';
import { Result } from '@badrap/result';
import { callerSub } from '../../auth';
import { parsePaging, parseRequest } from '../../utils';
import {
    create,
    deleteUserById,
    follow,
    getTotalPages,
    PublicUser,
    readPaged,
    readUserById,
    update,
} from '../repositories/user.repository';
import {
    CreateUserSchema,
    DeleteUserSchema,
    FollowTournamentSchema,
    UpdateUserSchema,
    User as UserSchema,
    UserRequestSchema,
} from '../validationSchemas/validationSchemas';
import mapRequestBodyToDatabaseBodyCreate from '../mappers';

async function handleResponse(res: Response, result: Result<PublicUser | PublicUser[] | null>, errCode: number) {
    if (result.isOk) {
        return res.status(200).json(result.value);
    }
    return res.status(errCode).json(result.error.message);
}

/** Everybody can change only their own account. */
function isOwnAccount(req: Request, res: Response, userSub: string) {
    if (userSub === callerSub(req)) {
        return true;
    }
    res.status(403).json({ message: 'This is not your account.' });
    return false;
}

export async function getUsers(req: Request, res: Response) {
    try {
        const request = await parseRequest(UserSchema, req, res);
        if (!request) return;

        const userQuery = req.query;
        const usersResult = await readPaged(userQuery);
        const totalPagesResult = await getTotalPages(userQuery);

        if (usersResult.isOk && totalPagesResult.isOk) {
            const { value: users } = usersResult;

            res.status(200).json({
                items: users,
                pagination: {
                    currentPage: parsePaging(userQuery).page,
                    totalPages: totalPagesResult.value,
                },
            });
        } else {
            await handleResponse(res, usersResult, 404);
        }
    } catch (error) {
        res.status(500).json(error);
    }
}

export async function getUserById(req: Request, res: Response) {
    const request = await parseRequest(UserRequestSchema, req, res);
    if (!request) return;

    const userSub = request.params.id;
    const result = await readUserById(userSub);
    await handleResponse(res, result, 404);
}

export async function createUser(req: Request, res: Response) {
    const request = await parseRequest(CreateUserSchema, req, res);
    if (!request) return;

    const userData = await mapRequestBodyToDatabaseBodyCreate({ ...request.body, sub: callerSub(req) });
    const result = await create(userData);
    await handleResponse(res, result, 500);
}

export async function updateUser(req: Request, res: Response) {
    const request = await parseRequest(UpdateUserSchema, req, res);
    if (!request) return;

    const id = request.params.id;
    if (!isOwnAccount(req, res, id)) return;

    const result = await update(id, request.body);
    await handleResponse(res, result, 404);
}

export async function deleteUser(req: Request, res: Response) {
    const parseResult = await parseRequest(DeleteUserSchema, req, res);
    if (!parseResult) return;

    const userId = parseResult.params.id;
    if (!isOwnAccount(req, res, userId)) return;

    const result = await deleteUserById(userId);
    await handleResponse(res, result, 404);
}

export async function followTournament(req: Request, res: Response) {
    const parseResult = await parseRequest(FollowTournamentSchema, req, res);
    if (!parseResult) return;

    const userSub = parseResult.params.id;
    if (!isOwnAccount(req, res, userSub)) return;

    const result = await follow(userSub, parseResult.body.id);
    await handleResponse(res, result, 404);
}

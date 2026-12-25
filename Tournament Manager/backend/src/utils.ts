import type { Request, Response } from 'express';
import { z, type ZodSchema, type ZodTypeDef } from 'zod';
import { fromZodError } from 'zod-validation-error';


/** Without the check a malformed id would end as a database error. */
export const objectId = z.string().regex(/^[0-9a-f]{24}$/i, 'Invalid id');

const MAX_PAGE_SIZE = 100;

export const parsePaging = (query: { page?: unknown, limit?: unknown }) => {
    const page = Math.max(parseInt(String(query.page), 10) || 1, 1);
    const limit = Math.min(Math.max(parseInt(String(query.limit), 10) || 10, 1), MAX_PAGE_SIZE);
    return { page, limit };
};

export class NotFoundError extends Error {
}

export class ConflictError extends Error {
}

export class InternalError extends Error {
}

export const handleRepositoryErrors = (e: Error, res: Response) => {
    if (e instanceof NotFoundError) {
        res.status(404).send({
            name: e.name || 'NotFoundError',
            message: e.message || 'Entity not found',
            cause: e.cause,
        });
    } else if (e instanceof InternalError) {
        res.status(500).send({
            name: e.name || 'InternalError',
            message: e.message || 'Something went wrong on our side.',
            cause: e.cause,
        });
    } else if (e instanceof ConflictError) {
        res.status(400).send({
            name: e.name || 'ConflictError', message: e.message || 'Conflict', cause: e.cause,
        });
    } else {
        res.status(500).send({
            name: 'UnknownError', message: 'Something went wrong.',
        });
    }
};

export const parseRequest = async <Output, Def extends ZodTypeDef = ZodTypeDef, Input = Output>(schema: ZodSchema<Output, Def, Input>,
                                                                                                req: Request,
                                                                                                res: Response) => {
    const parsedRequest = await schema.safeParseAsync(req);

    if (!parsedRequest.success) {
        const error = fromZodError(parsedRequest.error);
        const errorResponse: Error = {
            name: 'ValidationError', message: error.message,
        };
        res.status(400).send(errorResponse);
        return null;
    }

    return parsedRequest.data;
};

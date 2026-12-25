import { Prisma, PrismaClient } from '@prisma/client';

const prisma = new PrismaClient();

const MAX_ATTEMPTS = 10;
const WRITE_CONFLICT = 'P2034';

const isWriteConflict = (error: unknown) =>
    error instanceof Prisma.PrismaClientKnownRequestError && error.code === WRITE_CONFLICT;

/** Runs the operation in a transaction and repeats it when another request changed the same data. */
export async function withTransaction<T>(operation: (tx: Prisma.TransactionClient) => Promise<T>): Promise<T> {
    for (let attempt = 1; ; attempt++) {
        try {
            return await prisma.$transaction(operation);
        } catch (error) {
            if (!isWriteConflict(error) || attempt === MAX_ATTEMPTS) {
                throw error;
            }
            await new Promise((resolve) => { setTimeout(resolve, Math.random() * 20 * attempt); });
        }
    }
}

export default prisma;

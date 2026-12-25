// First, because the other modules read the environment when they are loaded.
import 'dotenv/config';
import express, { NextFunction, Request, Response } from 'express';
import cors from 'cors';
import { env } from 'process';
import userRouter from './Users/routers/user.router';
import tournamentRouter from './Tournaments/routers/tournament.router';
import nodeRouter from "./Node/routers/node.router";
import { UnauthorizedError } from 'express-oauth2-jwt-bearer';

const app = express();

const port = 8080;

app.use(cors());

app.use(express.json());

app.use(express.urlencoded({ extended: true }));

app.use('/user', userRouter);
app.use('/tournament', tournamentRouter);
app.use('/nodes', nodeRouter);

app.use((_req, res) => {
    res.status(404).send('Not found');
});

app.use((error: Error, _req: Request, res: Response, _next: NextFunction) => {
    if (error instanceof UnauthorizedError) {
        res.status(error.status).set(error.headers).json({ message: 'You need to be logged in.' });
        return;
    }
    // Errors from the body parser carry their own status.
    const status = (error as { status?: number }).status ?? 500;
    if (status >= 500) {
        console.error(error);
    }
    res.status(status).json({ message: status >= 500 ? 'Something went wrong on our side.' : error.message });
});

if (env.NODE_ENV !== 'test') {
    app.listen(port, () => {
        console.log(`[${new Date().toISOString()}] RESTful API for tournament is listening on port ${port}`);
    });
}

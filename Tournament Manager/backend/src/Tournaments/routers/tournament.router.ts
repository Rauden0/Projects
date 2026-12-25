import express from 'express';
import { requireLogin } from '../../auth';
import {
    connectUserToTournament,
    createInviteLink,
    createTournament,
    deleteTournament,
    getTournamentById,
    getTournaments,
    updateTournament,
} from '../controllers/tournament.controller';

const tournamentRouter = express.Router();
tournamentRouter.get('/', getTournaments);
tournamentRouter.get('/:id', getTournamentById);
tournamentRouter.post('/', requireLogin, createTournament);
tournamentRouter.patch('/:id', requireLogin, updateTournament);
tournamentRouter.delete('/:id', requireLogin, deleteTournament);
tournamentRouter.post('/invite/:id', requireLogin, createInviteLink);
tournamentRouter.patch('/join/:inviteId', requireLogin, connectUserToTournament)
export default tournamentRouter;

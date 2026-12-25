import express from 'express';
import { requireLogin } from '../../auth';
import {
    createUser,
    deleteUser,
    followTournament,
    getUserById,
    getUsers,
    updateUser,
} from '../controllers/user.controller';

const userRouter = express.Router();
userRouter.get('/', getUsers);
userRouter.get('/:id', getUserById);
userRouter.post('/', requireLogin, createUser);
userRouter.patch('/:id', requireLogin, updateUser);
userRouter.delete('/:id', requireLogin, deleteUser);
userRouter.patch('/follow/:id', requireLogin, followTournament);

export default userRouter;

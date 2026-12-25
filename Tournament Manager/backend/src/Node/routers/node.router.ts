import express from 'express';
import { requireLogin } from '../../auth';
import { advanceNode, getNodeById, getNodes, } from '../controllers/node.controller';

const nodeRouter = express.Router();
nodeRouter.get('/', getNodes);
nodeRouter.get('/:id', getNodeById);
nodeRouter.patch('/:id', requireLogin, advanceNode);
export default nodeRouter;

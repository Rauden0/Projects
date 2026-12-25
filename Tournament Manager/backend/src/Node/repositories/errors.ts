export enum NodeErrorType {
    NotFound = 'NOT_FOUND',
    Forbidden = 'FORBIDDEN',
    Conflict = 'CONFLICT',
    DatabaseError = 'DATABASE_ERROR',
}

export class NodeError extends Error {
    public type: NodeErrorType;
    constructor(message: string, type: NodeErrorType) {
        super(message);
        this.name = 'NodeError';
        this.type = type;
    }
}

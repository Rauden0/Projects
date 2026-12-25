namespace NodeJS {
    interface ProcessEnv {
        DATABASE_URL?: string;
        AUTH0_ISSUER_BASE_URL?: string;
        AUTH0_AUDIENCE?: string;
        NODE_ENV?: 'development' | 'production' | 'test';
    }
}

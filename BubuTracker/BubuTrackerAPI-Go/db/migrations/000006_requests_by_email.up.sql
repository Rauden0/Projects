-- A pending request is kept by the email its sender typed, whether or not that
-- email has an account, so nothing the sender can read tells them which emails
-- are registered. user_tracking now holds accepted edges only.
CREATE TABLE tracking_requests (
    id         UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tracker_id UUID NOT NULL REFERENCES users (id) ON DELETE CASCADE,
    email      TEXT NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT uq_tracking_requests_tracker_email UNIQUE (tracker_id, email),
    CONSTRAINT chk_tracking_requests_email_lowercase CHECK (email = lower(email))
);

CREATE INDEX idx_tracking_requests_email ON tracking_requests (email);

INSERT INTO tracking_requests (tracker_id, email, created_at)
SELECT t.tracker_id, u.email, t.created_at
FROM user_tracking t
JOIN users u ON u.id = t.tracked_user_id
WHERE t.status = 'pending';

DELETE FROM user_tracking WHERE status = 'pending';

DROP INDEX idx_user_tracking_tracked_user_id_status;
CREATE INDEX idx_user_tracking_tracked_user_id ON user_tracking (tracked_user_id);

ALTER TABLE user_tracking DROP CONSTRAINT chk_tracking_status;
ALTER TABLE user_tracking DROP COLUMN status;

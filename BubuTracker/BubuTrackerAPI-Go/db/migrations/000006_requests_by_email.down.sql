ALTER TABLE user_tracking ADD COLUMN status TEXT NOT NULL DEFAULT 'accepted';
ALTER TABLE user_tracking ALTER COLUMN status DROP DEFAULT;
ALTER TABLE user_tracking ADD CONSTRAINT chk_tracking_status CHECK (status IN ('pending', 'accepted'));

DROP INDEX idx_user_tracking_tracked_user_id;
CREATE INDEX idx_user_tracking_tracked_user_id_status ON user_tracking (tracked_user_id, status);

-- Requests to emails without an account have no place in the old schema.
INSERT INTO user_tracking (tracker_id, tracked_user_id, status, created_at)
SELECT r.tracker_id, u.id, 'pending', r.created_at
FROM tracking_requests r
JOIN users u ON u.email = r.email
WHERE u.id <> r.tracker_id
ON CONFLICT DO NOTHING;

DROP TABLE tracking_requests;

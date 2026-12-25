-- name: IsTrackingEmail :one
SELECT EXISTS (
    SELECT 1
    FROM user_tracking t
    JOIN users u ON u.id = t.tracked_user_id
    WHERE t.tracker_id = $1 AND u.email = $2
);

-- name: GetTrackedUsers :many
SELECT u.*
FROM user_tracking t
JOIN users u ON u.id = t.tracked_user_id
WHERE t.tracker_id = $1
ORDER BY u.email;

-- name: GetIncomingTrackingRequests :many
SELECT u.*
FROM users me
JOIN tracking_requests r ON r.email = me.email
JOIN users u ON u.id = r.tracker_id
WHERE me.id = $1 AND u.id <> me.id
ORDER BY u.email;

-- name: GetOutgoingTrackingRequests :many
-- No users join: whether the email has an account must not show.
SELECT * FROM tracking_requests WHERE tracker_id = $1 ORDER BY email;

-- name: GetFollowers :many
SELECT u.*
FROM user_tracking t
JOIN users u ON u.id = t.tracker_id
WHERE t.tracked_user_id = $1
ORDER BY u.email;

-- name: AddTrackingRequest :exec
INSERT INTO tracking_requests (tracker_id, email) VALUES ($1, $2);

-- name: AcceptTrackingRequest :execrows
-- Turns the request into an accepted edge; 0 rows means no such pending request.
WITH request AS (
    DELETE FROM tracking_requests r
    WHERE r.tracker_id = @tracker_id
      AND r.tracker_id <> @tracked_user_id
      AND r.email = (SELECT email FROM users WHERE id = @tracked_user_id)
    RETURNING r.tracker_id
)
INSERT INTO user_tracking (tracker_id, tracked_user_id)
SELECT request.tracker_id, @tracked_user_id FROM request
ON CONFLICT (tracker_id, tracked_user_id) DO UPDATE SET created_at = user_tracking.created_at;

-- name: RemoveTracking :exec
DELETE FROM user_tracking WHERE tracker_id = $1 AND tracked_user_id = $2;

-- name: CancelTrackingRequest :exec
DELETE FROM tracking_requests WHERE tracker_id = $1 AND id = $2;

-- name: RejectTrackingRequest :exec
DELETE FROM tracking_requests
WHERE tracker_id = @tracker_id
  AND email = (SELECT u.email FROM users u WHERE u.id = @tracked_user_id);

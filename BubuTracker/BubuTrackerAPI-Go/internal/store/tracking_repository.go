package store

import (
	"context"

	"github.com/google/uuid"

	"github.com/Rauden0/bubutracker-api/internal/domain"
	"github.com/Rauden0/bubutracker-api/internal/store/sqlc"
)

type TrackingRepository struct {
	q *sqlc.Queries
}

func NewTrackingRepository(q *sqlc.Queries) *TrackingRepository {
	return &TrackingRepository{q: q}
}

func (r *TrackingRepository) IsTrackingEmail(ctx context.Context, trackerID uuid.UUID, email string) (bool, error) {
	tracking, err := r.q.IsTrackingEmail(ctx, sqlc.IsTrackingEmailParams{
		TrackerID: trackerID,
		Email:     email,
	})
	return tracking, mapError(err)
}

func (r *TrackingRepository) GetTrackedUsers(ctx context.Context, trackerID uuid.UUID) ([]domain.User, error) {
	users, err := r.q.GetTrackedUsers(ctx, trackerID)
	if err != nil {
		return nil, mapError(err)
	}
	return toDomainUsers(users), nil
}

func (r *TrackingRepository) GetIncomingRequests(ctx context.Context, trackedUserID uuid.UUID) ([]domain.User, error) {
	users, err := r.q.GetIncomingTrackingRequests(ctx, trackedUserID)
	if err != nil {
		return nil, mapError(err)
	}
	return toDomainUsers(users), nil
}

func (r *TrackingRepository) GetOutgoingRequests(ctx context.Context, trackerID uuid.UUID) ([]domain.TrackingRequest, error) {
	requests, err := r.q.GetOutgoingTrackingRequests(ctx, trackerID)
	if err != nil {
		return nil, mapError(err)
	}
	result := make([]domain.TrackingRequest, len(requests))
	for i, request := range requests {
		result[i] = domain.TrackingRequest{
			ID:        request.ID,
			Email:     request.Email,
			CreatedAt: request.CreatedAt.Time,
		}
	}
	return result, nil
}

func (r *TrackingRepository) GetFollowers(ctx context.Context, trackedUserID uuid.UUID) ([]domain.User, error) {
	users, err := r.q.GetFollowers(ctx, trackedUserID)
	if err != nil {
		return nil, mapError(err)
	}
	return toDomainUsers(users), nil
}

func (r *TrackingRepository) AddRequest(ctx context.Context, trackerID uuid.UUID, email string) error {
	err := r.q.AddTrackingRequest(ctx, sqlc.AddTrackingRequestParams{
		TrackerID: trackerID,
		Email:     email,
	})
	return mapError(err)
}

func (r *TrackingRepository) Accept(ctx context.Context, trackerID, trackedUserID uuid.UUID) error {
	rows, err := r.q.AcceptTrackingRequest(ctx, sqlc.AcceptTrackingRequestParams{
		TrackerID:     trackerID,
		TrackedUserID: trackedUserID,
	})
	if err != nil {
		return mapError(err)
	}
	if rows == 0 {
		return domain.ErrNotFound
	}
	return nil
}

func (r *TrackingRepository) Remove(ctx context.Context, trackerID, trackedUserID uuid.UUID) error {
	err := r.q.RemoveTracking(ctx, sqlc.RemoveTrackingParams{
		TrackerID:     trackerID,
		TrackedUserID: trackedUserID,
	})
	return mapError(err)
}

func (r *TrackingRepository) CancelRequest(ctx context.Context, trackerID, requestID uuid.UUID) error {
	err := r.q.CancelTrackingRequest(ctx, sqlc.CancelTrackingRequestParams{
		TrackerID: trackerID,
		ID:        requestID,
	})
	return mapError(err)
}

func (r *TrackingRepository) RejectRequest(ctx context.Context, trackerID, trackedUserID uuid.UUID) error {
	err := r.q.RejectTrackingRequest(ctx, sqlc.RejectTrackingRequestParams{
		TrackerID:     trackerID,
		TrackedUserID: trackedUserID,
	})
	return mapError(err)
}

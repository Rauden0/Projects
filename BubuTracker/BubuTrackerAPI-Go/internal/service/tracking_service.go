package service

import (
	"context"
	"fmt"
	"net/mail"

	"github.com/google/uuid"

	"github.com/Rauden0/bubutracker-api/internal/domain"
)

// Longest address SMTP can deliver to (RFC 5321).
const maxEmailLength = 254

type TrackingService struct {
	users    UserRepository
	tracking TrackingRepository
}

func NewTrackingService(users UserRepository, tracking TrackingRepository) *TrackingService {
	return &TrackingService{users: users, tracking: tracking}
}

func (s *TrackingService) ListTracked(ctx context.Context, trackerID uuid.UUID) ([]domain.User, error) {
	return s.tracking.GetTrackedUsers(ctx, trackerID)
}

func (s *TrackingService) ListIncomingRequests(ctx context.Context, trackedUserID uuid.UUID) ([]domain.User, error) {
	return s.tracking.GetIncomingRequests(ctx, trackedUserID)
}

func (s *TrackingService) ListOutgoingRequests(ctx context.Context, trackerID uuid.UUID) ([]domain.TrackingRequest, error) {
	return s.tracking.GetOutgoingRequests(ctx, trackerID)
}

func (s *TrackingService) ListFollowers(ctx context.Context, trackedUserID uuid.UUID) ([]domain.User, error) {
	return s.tracking.GetFollowers(ctx, trackedUserID)
}

// AddTracking stores a request for the email. It never looks up whether the
// email has an account: any difference the caller could see would let them find
// out which emails are registered. The request shows up for that person once
// they sign in with the email.
func (s *TrackingService) AddTracking(ctx context.Context, trackerID uuid.UUID, email string) error {
	email = normalizeEmail(email)
	if email == "" {
		return fmt.Errorf("%w: email is required", domain.ErrInvalidArgument)
	}
	if !isEmail(email) {
		return fmt.Errorf("%w: email is not valid", domain.ErrInvalidArgument)
	}

	tracker, err := s.users.GetByID(ctx, trackerID)
	if err != nil {
		return err
	}
	if tracker.Email == email {
		return domain.ErrSelfTracking
	}

	// Only true once that person has accepted, so it gives nothing away.
	alreadyTracking, err := s.tracking.IsTrackingEmail(ctx, trackerID, email)
	if err != nil {
		return err
	}
	if alreadyTracking {
		return domain.ErrAlreadyExists
	}

	return s.tracking.AddRequest(ctx, trackerID, email)
}

func (s *TrackingService) AcceptTracking(ctx context.Context, trackedUserID, trackerID uuid.UUID) error {
	return s.tracking.Accept(ctx, trackerID, trackedUserID)
}

// RemoveTracking takes the ID of a tracked user or of a pending request, as
// listed by ListTracked and ListOutgoingRequests.
func (s *TrackingService) RemoveTracking(ctx context.Context, trackerID, id uuid.UUID) error {
	if err := s.tracking.CancelRequest(ctx, trackerID, id); err != nil {
		return err
	}
	return s.tracking.Remove(ctx, trackerID, id)
}

// RemoveFollower rejects a pending request or revokes an accepted follower.
func (s *TrackingService) RemoveFollower(ctx context.Context, trackedUserID, trackerID uuid.UUID) error {
	if err := s.tracking.RejectRequest(ctx, trackerID, trackedUserID); err != nil {
		return err
	}
	return s.tracking.Remove(ctx, trackerID, trackedUserID)
}

func isEmail(email string) bool {
	if len(email) > maxEmailLength {
		return false
	}
	parsed, err := mail.ParseAddress(email)
	return err == nil && parsed.Address == email
}

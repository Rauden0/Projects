package service_test

import (
	"context"
	"strings"
	"testing"

	"github.com/google/uuid"
	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"

	"github.com/Rauden0/bubutracker-api/internal/domain"
	"github.com/Rauden0/bubutracker-api/internal/service"
)

func TestTrackingService_AddTracking_SenderCannotTellWhetherTheEmailHasAnAccount(t *testing.T) {
	users := newFakeUserRepo()
	tracker := domain.User{ID: uuid.New(), Auth0SubjectID: "auth0|1", Email: "tracker@example.com"}
	users.seed(tracker)
	target := domain.User{ID: uuid.New(), Auth0SubjectID: "auth0|2", Email: "target@example.com", FirstName: "Tara"}
	users.seed(target)
	svc := service.NewTrackingService(users, newFakeTrackingRepo(users))
	ctx := context.Background()

	for _, email := range []string{target.Email, "ghost@example.com"} {
		require.NoError(t, svc.AddTracking(ctx, tracker.ID, email))
		require.ErrorIs(t, svc.AddTracking(ctx, tracker.ID, email), domain.ErrAlreadyExists)

		outgoing, err := svc.ListOutgoingRequests(ctx, tracker.ID)
		require.NoError(t, err)
		require.Len(t, outgoing, 1)
		assert.Equal(t, email, outgoing[0].Email)
		assert.NotEqual(t, target.ID, outgoing[0].ID)

		require.NoError(t, svc.RemoveTracking(ctx, tracker.ID, outgoing[0].ID))
		outgoing, err = svc.ListOutgoingRequests(ctx, tracker.ID)
		require.NoError(t, err)
		assert.Empty(t, outgoing)
	}
}

func TestTrackingService_AddTracking_RequestWaitsForTheAccount(t *testing.T) {
	users := newFakeUserRepo()
	tracker := domain.User{ID: uuid.New(), Auth0SubjectID: "auth0|1", Email: "tracker@example.com"}
	users.seed(tracker)
	svc := service.NewTrackingService(users, newFakeTrackingRepo(users))
	ctx := context.Background()
	require.NoError(t, svc.AddTracking(ctx, tracker.ID, "later@example.com"))

	later := domain.User{ID: uuid.New(), Auth0SubjectID: "auth0|2", Email: "later@example.com"}
	users.seed(later)

	requests, err := svc.ListIncomingRequests(ctx, later.ID)
	require.NoError(t, err)
	require.Len(t, requests, 1)
	assert.Equal(t, tracker.ID, requests[0].ID)
}

func TestTrackingService_AddTracking_RejectsWhatIsNotAnEmail(t *testing.T) {
	users := newFakeUserRepo()
	tracker := domain.User{ID: uuid.New(), Email: "tracker@example.com"}
	users.seed(tracker)
	svc := service.NewTrackingService(users, newFakeTrackingRepo(users))

	for _, email := range []string{"", "nobody", "a@b\x00.com", "Bob <bob@example.com>", strings.Repeat("a", 250) + "@example.com"} {
		err := svc.AddTracking(context.Background(), tracker.ID, email)
		assert.ErrorIs(t, err, domain.ErrInvalidArgument, email)
	}
}

func TestTrackingService_AddTracking_MatchesEmailCaseInsensitively(t *testing.T) {
	users := newFakeUserRepo()
	tracker := domain.User{ID: uuid.New(), Email: "tracker@example.com"}
	target := domain.User{ID: uuid.New(), Email: "target@example.com"}
	users.seed(tracker)
	users.seed(target)

	tracking := newFakeTrackingRepo(users)
	svc := service.NewTrackingService(users, tracking)

	err := svc.AddTracking(context.Background(), tracker.ID, "Target@Example.COM")

	assert.NoError(t, err)
}

func TestTrackingService_AddTracking_RejectsSelfTracking(t *testing.T) {
	users := newFakeUserRepo()
	me := domain.User{ID: uuid.New(), Email: "me@example.com"}
	users.seed(me)
	svc := service.NewTrackingService(users, newFakeTrackingRepo(users))

	err := svc.AddTracking(context.Background(), me.ID, "me@example.com")

	assert.ErrorIs(t, err, domain.ErrSelfTracking)
}

func TestTrackingService_AddTracking_RejectsDuplicate(t *testing.T) {
	users := newFakeUserRepo()
	tracker := domain.User{ID: uuid.New(), Email: "tracker@example.com"}
	target := domain.User{ID: uuid.New(), Email: "target@example.com"}
	users.seed(tracker)
	users.seed(target)

	tracking := newFakeTrackingRepo(users)
	svc := service.NewTrackingService(users, tracking)

	require.NoError(t, svc.AddTracking(context.Background(), tracker.ID, target.Email))

	err := svc.AddTracking(context.Background(), tracker.ID, target.Email)
	assert.ErrorIs(t, err, domain.ErrAlreadyExists)
}

func TestTrackingService_AddTracking_CreatesPendingRequestNotVisibleYet(t *testing.T) {
	users := newFakeUserRepo()
	tracker := domain.User{ID: uuid.New(), Email: "tracker@example.com"}
	target := domain.User{ID: uuid.New(), Email: "target@example.com", FirstName: "Tara", LastName: "Get"}
	users.seed(tracker)
	users.seed(target)

	tracking := newFakeTrackingRepo(users)
	svc := service.NewTrackingService(users, tracking)

	require.NoError(t, svc.AddTracking(context.Background(), tracker.ID, target.Email))

	tracked, err := svc.ListTracked(context.Background(), tracker.ID)
	require.NoError(t, err)
	assert.Empty(t, tracked, "a pending request must not grant tracking visibility yet")

	outgoing, err := svc.ListOutgoingRequests(context.Background(), tracker.ID)
	require.NoError(t, err)
	require.Len(t, outgoing, 1)
	assert.Equal(t, target.Email, outgoing[0].Email)

	requests, err := svc.ListIncomingRequests(context.Background(), target.ID)
	require.NoError(t, err)
	require.Len(t, requests, 1)
	assert.Equal(t, tracker.Email, requests[0].Email)
}

func TestTrackingService_AcceptTracking_GrantsVisibility(t *testing.T) {
	users := newFakeUserRepo()
	tracker := domain.User{ID: uuid.New(), Email: "tracker@example.com"}
	target := domain.User{ID: uuid.New(), Email: "target@example.com"}
	users.seed(tracker)
	users.seed(target)

	tracking := newFakeTrackingRepo(users)
	svc := service.NewTrackingService(users, tracking)
	require.NoError(t, svc.AddTracking(context.Background(), tracker.ID, target.Email))

	require.NoError(t, svc.AcceptTracking(context.Background(), target.ID, tracker.ID))

	tracked, err := svc.ListTracked(context.Background(), tracker.ID)
	require.NoError(t, err)
	require.Len(t, tracked, 1)
	assert.Equal(t, target.Email, tracked[0].Email)

	followers, err := svc.ListFollowers(context.Background(), target.ID)
	require.NoError(t, err)
	require.Len(t, followers, 1)
	assert.Equal(t, tracker.Email, followers[0].Email)

	requests, err := svc.ListIncomingRequests(context.Background(), target.ID)
	require.NoError(t, err)
	assert.Empty(t, requests, "an accepted request must no longer appear as pending")
}

func TestTrackingService_AcceptTracking_RejectsWhenNoPendingRequest(t *testing.T) {
	users := newFakeUserRepo()
	svc := service.NewTrackingService(users, newFakeTrackingRepo(users))

	err := svc.AcceptTracking(context.Background(), uuid.New(), uuid.New())

	assert.ErrorIs(t, err, domain.ErrNotFound)
}

func TestTrackingService_RemoveTracking_IsIdempotent(t *testing.T) {
	users := newFakeUserRepo()
	svc := service.NewTrackingService(users, newFakeTrackingRepo(users))

	err := svc.RemoveTracking(context.Background(), uuid.New(), uuid.New())

	assert.NoError(t, err)
}

func TestTrackingService_RemoveFollower_RejectsAPendingRequest(t *testing.T) {
	users := newFakeUserRepo()
	tracker := domain.User{ID: uuid.New(), Email: "tracker@example.com"}
	target := domain.User{ID: uuid.New(), Email: "target@example.com"}
	users.seed(tracker)
	users.seed(target)

	tracking := newFakeTrackingRepo(users)
	svc := service.NewTrackingService(users, tracking)
	require.NoError(t, svc.AddTracking(context.Background(), tracker.ID, target.Email))

	require.NoError(t, svc.RemoveFollower(context.Background(), target.ID, tracker.ID))

	requests, err := svc.ListIncomingRequests(context.Background(), target.ID)
	require.NoError(t, err)
	assert.Empty(t, requests)

	assert.NoError(t, svc.AddTracking(context.Background(), tracker.ID, target.Email))
}

//go:build integration

package store_test

import (
	"context"
	"testing"

	"github.com/stretchr/testify/assert"
	"github.com/stretchr/testify/require"

	"github.com/Rauden0/bubutracker-api/internal/domain"
	"github.com/Rauden0/bubutracker-api/internal/store"
)

func TestTrackingRepository_IsTrackingEmail_OnlyOnceAccepted(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	tracker, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "tracker@example.com", "T", "T")
	require.NoError(t, err)
	target, err := users.UpsertByAuth0Subject(ctx, "auth0|2", "target@example.com", "X", "Y")
	require.NoError(t, err)

	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, target.Email))
	tracks, err := tracking.IsTrackingEmail(ctx, tracker.ID, target.Email)
	require.NoError(t, err)
	assert.False(t, tracks)

	require.NoError(t, tracking.Accept(ctx, tracker.ID, target.ID))
	tracks, err = tracking.IsTrackingEmail(ctx, tracker.ID, target.Email)
	require.NoError(t, err)
	assert.True(t, tracks)

	outgoing, err := tracking.GetOutgoingRequests(ctx, tracker.ID)
	require.NoError(t, err)
	assert.Empty(t, outgoing, "accepting must use the request up")
}

func TestTrackingRepository_RequestWaitsForTheAccount(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	tracker, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "tracker@example.com", "T", "T")
	require.NoError(t, err)
	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, "later@example.com"))

	later, err := users.UpsertByAuth0Subject(ctx, "auth0|2", "later@example.com", "L", "L")
	require.NoError(t, err)

	incoming, err := tracking.GetIncomingRequests(ctx, later.ID)
	require.NoError(t, err)
	require.Len(t, incoming, 1)
	assert.Equal(t, tracker.ID, incoming[0].ID)
}

func TestTrackingRepository_CancelAndRejectRequest(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	tracker, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "tracker@example.com", "T", "T")
	require.NoError(t, err)
	target, err := users.UpsertByAuth0Subject(ctx, "auth0|2", "target@example.com", "X", "Y")
	require.NoError(t, err)

	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, target.Email))
	outgoing, err := tracking.GetOutgoingRequests(ctx, tracker.ID)
	require.NoError(t, err)
	require.Len(t, outgoing, 1)

	require.NoError(t, tracking.CancelRequest(ctx, target.ID, outgoing[0].ID))
	outgoing, err = tracking.GetOutgoingRequests(ctx, tracker.ID)
	require.NoError(t, err)
	require.Len(t, outgoing, 1, "only the sender may cancel")

	require.NoError(t, tracking.CancelRequest(ctx, tracker.ID, outgoing[0].ID))
	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, target.Email))
	require.NoError(t, tracking.RejectRequest(ctx, tracker.ID, target.ID))

	incoming, err := tracking.GetIncomingRequests(ctx, target.ID)
	require.NoError(t, err)
	assert.Empty(t, incoming)
}

func TestTrackingRepository_Add_DuplicateReturnsAlreadyExists(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	tracker, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "tracker@example.com", "T", "T")
	require.NoError(t, err)
	target, err := users.UpsertByAuth0Subject(ctx, "auth0|2", "target@example.com", "X", "Y")
	require.NoError(t, err)

	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, target.Email))

	err = tracking.AddRequest(ctx, tracker.ID, target.Email)

	assert.ErrorIs(t, err, domain.ErrAlreadyExists)
}

func TestTrackingRepository_Accept_RejectsSelfTracking(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	user, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "solo@example.com", "S", "S")
	require.NoError(t, err)
	require.NoError(t, tracking.AddRequest(ctx, user.ID, user.Email))

	incoming, err := tracking.GetIncomingRequests(ctx, user.ID)
	require.NoError(t, err)
	assert.Empty(t, incoming)
	assert.ErrorIs(t, tracking.Accept(ctx, user.ID, user.ID), domain.ErrNotFound)
}

func TestTrackingRepository_Remove_IsIdempotent(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	tracker, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "tracker@example.com", "T", "T")
	require.NoError(t, err)
	target, err := users.UpsertByAuth0Subject(ctx, "auth0|2", "target@example.com", "X", "Y")
	require.NoError(t, err)

	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, target.Email))
	require.NoError(t, tracking.Accept(ctx, tracker.ID, target.ID))
	require.NoError(t, tracking.Remove(ctx, tracker.ID, target.ID))
	require.NoError(t, tracking.Remove(ctx, tracker.ID, target.ID), "removing twice must still not error")

	followers, err := tracking.GetFollowers(ctx, target.ID)
	require.NoError(t, err)
	assert.Empty(t, followers)
}

func TestTrackingRepository_GetTrackedUsers_OrderedByEmail(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	tracker, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "tracker@example.com", "T", "T")
	require.NoError(t, err)
	zed, err := users.UpsertByAuth0Subject(ctx, "auth0|z", "zed@example.com", "Z", "Z")
	require.NoError(t, err)
	amy, err := users.UpsertByAuth0Subject(ctx, "auth0|a", "amy@example.com", "A", "A")
	require.NoError(t, err)

	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, zed.Email))
	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, amy.Email))
	require.NoError(t, tracking.Accept(ctx, tracker.ID, zed.ID))
	require.NoError(t, tracking.Accept(ctx, tracker.ID, amy.ID))

	result, err := tracking.GetTrackedUsers(ctx, tracker.ID)

	require.NoError(t, err)
	require.Len(t, result, 2)
	assert.Equal(t, "amy@example.com", result[0].Email)
	assert.Equal(t, "zed@example.com", result[1].Email)
}

func TestTrackingRepository_PendingRequestGrantsNoVisibilityUntilAccepted(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	tracker, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "tracker@example.com", "T", "T")
	require.NoError(t, err)
	target, err := users.UpsertByAuth0Subject(ctx, "auth0|2", "target@example.com", "X", "Y")
	require.NoError(t, err)

	require.NoError(t, tracking.AddRequest(ctx, tracker.ID, target.Email))

	tracked, err := tracking.GetTrackedUsers(ctx, tracker.ID)
	require.NoError(t, err)
	assert.Empty(t, tracked, "a pending request must not grant tracking visibility")

	incoming, err := tracking.GetIncomingRequests(ctx, target.ID)
	require.NoError(t, err)
	require.Len(t, incoming, 1)
	assert.Equal(t, "tracker@example.com", incoming[0].Email)

	require.NoError(t, tracking.Accept(ctx, tracker.ID, target.ID))

	tracked, err = tracking.GetTrackedUsers(ctx, tracker.ID)
	require.NoError(t, err)
	require.Len(t, tracked, 1)
	assert.Equal(t, "target@example.com", tracked[0].Email)

	followers, err := tracking.GetFollowers(ctx, target.ID)
	require.NoError(t, err)
	require.Len(t, followers, 1)
	assert.Equal(t, "tracker@example.com", followers[0].Email)

	incoming, err = tracking.GetIncomingRequests(ctx, target.ID)
	require.NoError(t, err)
	assert.Empty(t, incoming, "an accepted request must no longer appear as pending")
}

func TestTrackingRepository_Accept_ReturnsNotFoundWhenNoPendingRequest(t *testing.T) {
	_, queries := setupDB(t)
	users := store.NewUserRepository(queries)
	tracking := store.NewTrackingRepository(queries)
	ctx := context.Background()

	tracker, err := users.UpsertByAuth0Subject(ctx, "auth0|1", "tracker@example.com", "T", "T")
	require.NoError(t, err)
	target, err := users.UpsertByAuth0Subject(ctx, "auth0|2", "target@example.com", "X", "Y")
	require.NoError(t, err)

	err = tracking.Accept(ctx, tracker.ID, target.ID)

	assert.ErrorIs(t, err, domain.ErrNotFound)
}

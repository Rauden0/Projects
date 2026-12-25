package service_test

import (
	"context"

	"github.com/google/uuid"

	"github.com/Rauden0/bubutracker-api/internal/domain"
)

type fakeUserRepo struct {
	byID      map[uuid.UUID]domain.User
	bySubject map[string]uuid.UUID
	byEmail   map[string]uuid.UUID
	deleted   map[uuid.UUID]bool
}

func newFakeUserRepo() *fakeUserRepo {
	return &fakeUserRepo{
		byID:      map[uuid.UUID]domain.User{},
		bySubject: map[string]uuid.UUID{},
		byEmail:   map[string]uuid.UUID{},
		deleted:   map[uuid.UUID]bool{},
	}
}

func (f *fakeUserRepo) seed(u domain.User) {
	f.byID[u.ID] = u
	f.bySubject[u.Auth0SubjectID] = u.ID
	f.byEmail[u.Email] = u.ID
}

func (f *fakeUserRepo) GetByID(_ context.Context, id uuid.UUID) (domain.User, error) {
	u, ok := f.byID[id]
	if !ok {
		return domain.User{}, domain.ErrNotFound
	}
	return u, nil
}

func (f *fakeUserRepo) GetByAuth0SubjectID(_ context.Context, subjectID string) (domain.User, error) {
	id, ok := f.bySubject[subjectID]
	if !ok {
		return domain.User{}, domain.ErrNotFound
	}
	return f.byID[id], nil
}

// Mirrors ON CONFLICT (auth0_subject_id) + users.email UNIQUE → ErrEmailConflict.
func (f *fakeUserRepo) UpsertByAuth0Subject(_ context.Context, subjectID, email, firstName, lastName string) (domain.User, error) {
	if id, ok := f.bySubject[subjectID]; ok {
		if ownerID, taken := f.byEmail[email]; taken && ownerID != id {
			return domain.User{}, domain.ErrEmailConflict
		}
		u := f.byID[id]
		u.Email = email
		f.seed(u)
		return u, nil
	}

	if _, taken := f.byEmail[email]; taken {
		return domain.User{}, domain.ErrEmailConflict
	}

	u := domain.User{
		ID:             uuid.New(),
		Auth0SubjectID: subjectID,
		Email:          email,
		FirstName:      firstName,
		LastName:       lastName,
	}
	f.seed(u)
	return u, nil
}

func (f *fakeUserRepo) UpdateProfile(_ context.Context, id uuid.UUID, firstName, lastName, markerColor *string) (domain.User, error) {
	u, ok := f.byID[id]
	if !ok {
		return domain.User{}, domain.ErrNotFound
	}
	if firstName != nil {
		u.FirstName = *firstName
	}
	if lastName != nil {
		u.LastName = *lastName
	}
	if markerColor != nil {
		u.MarkerColor = *markerColor
	}
	f.seed(u)
	return u, nil
}

// Mirrors migration 000005: cascades to every tracking edge involving this user.
func (f *fakeUserRepo) Delete(_ context.Context, id uuid.UUID) error {
	u, ok := f.byID[id]
	if !ok {
		return domain.ErrNotFound
	}
	delete(f.byID, id)
	delete(f.bySubject, u.Auth0SubjectID)
	delete(f.byEmail, u.Email)
	f.deleted[id] = true
	return nil
}

type fakeLocationRepo struct {
	byUser map[uuid.UUID]domain.Location
}

func newFakeLocationRepo() *fakeLocationRepo {
	return &fakeLocationRepo{byUser: map[uuid.UUID]domain.Location{}}
}

func (f *fakeLocationRepo) Upsert(_ context.Context, userID uuid.UUID, latitude, longitude float64) (domain.Location, error) {
	loc := domain.Location{UserID: userID, Latitude: latitude, Longitude: longitude}
	f.byUser[userID] = loc
	return loc, nil
}

func (f *fakeLocationRepo) GetTrackedLocations(_ context.Context, _ uuid.UUID) ([]domain.TrackedLocation, error) {
	var result []domain.TrackedLocation
	for _, loc := range f.byUser {
		loc := loc
		result = append(result, domain.TrackedLocation{Location: &loc})
	}
	return result, nil
}

type trackingKey struct {
	tracker, tracked uuid.UUID
}

// Mirrors migration 000006: requests are kept by email, edges are accepted ones.
type fakeTrackingRepo struct {
	users    *fakeUserRepo
	edges    map[trackingKey]bool
	requests map[uuid.UUID]domain.TrackingRequest
	senders  map[uuid.UUID]uuid.UUID
}

func newFakeTrackingRepo(users *fakeUserRepo) *fakeTrackingRepo {
	return &fakeTrackingRepo{
		users:    users,
		edges:    map[trackingKey]bool{},
		requests: map[uuid.UUID]domain.TrackingRequest{},
		senders:  map[uuid.UUID]uuid.UUID{},
	}
}

func (f *fakeTrackingRepo) IsTrackingEmail(_ context.Context, trackerID uuid.UUID, email string) (bool, error) {
	id, ok := f.users.byEmail[email]
	return ok && f.edges[trackingKey{trackerID, id}], nil
}

func (f *fakeTrackingRepo) GetTrackedUsers(_ context.Context, trackerID uuid.UUID) ([]domain.User, error) {
	var result []domain.User
	for k := range f.edges {
		if k.tracker == trackerID {
			result = append(result, f.users.byID[k.tracked])
		}
	}
	return result, nil
}

func (f *fakeTrackingRepo) GetIncomingRequests(_ context.Context, trackedUserID uuid.UUID) ([]domain.User, error) {
	var result []domain.User
	for id, request := range f.requests {
		if request.Email == f.users.byID[trackedUserID].Email {
			result = append(result, f.users.byID[f.senders[id]])
		}
	}
	return result, nil
}

func (f *fakeTrackingRepo) GetOutgoingRequests(_ context.Context, trackerID uuid.UUID) ([]domain.TrackingRequest, error) {
	var result []domain.TrackingRequest
	for id, request := range f.requests {
		if f.senders[id] == trackerID {
			result = append(result, request)
		}
	}
	return result, nil
}

func (f *fakeTrackingRepo) GetFollowers(_ context.Context, trackedUserID uuid.UUID) ([]domain.User, error) {
	var result []domain.User
	for k := range f.edges {
		if k.tracked == trackedUserID {
			result = append(result, f.users.byID[k.tracker])
		}
	}
	return result, nil
}

func (f *fakeTrackingRepo) find(trackerID uuid.UUID, email string) (uuid.UUID, bool) {
	for id, request := range f.requests {
		if f.senders[id] == trackerID && request.Email == email {
			return id, true
		}
	}
	return uuid.Nil, false
}

func (f *fakeTrackingRepo) AddRequest(_ context.Context, trackerID uuid.UUID, email string) error {
	if _, exists := f.find(trackerID, email); exists {
		return domain.ErrAlreadyExists
	}
	id := uuid.New()
	f.requests[id] = domain.TrackingRequest{ID: id, Email: email}
	f.senders[id] = trackerID
	return nil
}

func (f *fakeTrackingRepo) Accept(_ context.Context, trackerID, trackedUserID uuid.UUID) error {
	id, ok := f.find(trackerID, f.users.byID[trackedUserID].Email)
	if !ok {
		return domain.ErrNotFound
	}
	delete(f.requests, id)
	f.edges[trackingKey{trackerID, trackedUserID}] = true
	return nil
}

func (f *fakeTrackingRepo) Remove(_ context.Context, trackerID, trackedUserID uuid.UUID) error {
	delete(f.edges, trackingKey{trackerID, trackedUserID})
	return nil
}

func (f *fakeTrackingRepo) CancelRequest(_ context.Context, trackerID, requestID uuid.UUID) error {
	if f.senders[requestID] == trackerID {
		delete(f.requests, requestID)
	}
	return nil
}

func (f *fakeTrackingRepo) RejectRequest(_ context.Context, trackerID, trackedUserID uuid.UUID) error {
	if id, ok := f.find(trackerID, f.users.byID[trackedUserID].Email); ok {
		delete(f.requests, id)
	}
	return nil
}

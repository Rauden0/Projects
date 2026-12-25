package cz.muni.fi.pa165.spring2025.group1.team4.steward_service.flight.integration;

import cz.muni.fi.pa165.spring2025.group1.team4.steward_service.flight.Flight;
import cz.muni.fi.pa165.spring2025.group1.team4.steward_service.flight.FlightRepository;
import cz.muni.fi.pa165.spring2025.group1.team4.steward_service.flight.jms.FlightService;
import cz.muni.fi.pa165.spring2025.group1.team4.steward_service.steward.Steward;
import cz.muni.fi.pa165.spring2025.group1.team4.steward_service.steward.StewardService;
import cz.muni.fi.pa165.spring2025.group1.team4.steward_service.steward.jms.StewardEventDispatcher;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.autoconfigure.orm.jpa.DataJpaTest;
import org.springframework.boot.test.autoconfigure.orm.jpa.TestEntityManager;
import org.springframework.context.annotation.Import;
import org.springframework.test.context.bean.override.mockito.MockitoBean;

import java.time.LocalDateTime;
import java.util.HashSet;
import java.util.Set;

import static org.assertj.core.api.Assertions.assertThat;

@DataJpaTest
@Import({FlightService.class, StewardService.class})
class FlightStewardAssignmentTest {
    private static final LocalDateTime DEPARTURE = LocalDateTime.of(2030, 1, 1, 8, 0);

    @Autowired
    private TestEntityManager entityManager;

    @Autowired
    private FlightService flightService;

    @Autowired
    private StewardService stewardService;

    @Autowired
    private FlightRepository flightRepository;

    @MockitoBean
    private StewardEventDispatcher dispatcher;

    private Steward steward;

    @BeforeEach
    void assignStewardToFlight() {
        steward = entityManager.persist(Steward.named("Jane", "Doe"));
        Flight flight = flight(DEPARTURE.plusHours(2));
        flight.setStewards(new HashSet<>(Set.of(steward)));
        entityManager.persist(flight);
        entityManager.flush();
        entityManager.clear();
    }

    @Test
    void updatedFlightKeepsItsStewards() {
        flightService.update(flight(DEPARTURE.plusHours(3)));
        entityManager.flush();
        entityManager.clear();

        Flight updated = entityManager.find(Flight.class, 1L);
        assertThat(updated.getArrivalTime()).isEqualTo(DEPARTURE.plusHours(3));
        assertThat(updated.getStewards()).containsExactly(steward);
    }

    @Test
    void deletedStewardLeavesTheFlight() {
        stewardService.deleteSteward(Steward.withId(steward.getId()));
        entityManager.flush();
        entityManager.clear();

        assertThat(entityManager.find(Steward.class, steward.getId())).isNull();
        assertThat(entityManager.find(Flight.class, 1L).getStewards()).isEmpty();
    }

    @Test
    void stewardIsBusyWhenTheNewFlightSurroundsTheirFlight() {
        assertThat(flightRepository.existsFlightWithStewardBetweenGivenTimes(
                steward, DEPARTURE.minusHours(1), DEPARTURE.plusHours(5))).isTrue();
        assertThat(flightRepository.existsFlightWithStewardBetweenGivenTimes(
                steward, DEPARTURE.plusHours(3), DEPARTURE.plusHours(5))).isFalse();
    }

    private static Flight flight(LocalDateTime arrival) {
        Flight flight = Flight.spanning(DEPARTURE, arrival);
        flight.setId(1L);
        return flight;
    }
}

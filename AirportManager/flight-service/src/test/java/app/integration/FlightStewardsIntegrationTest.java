package app.integration;

import app.entity.Flight;
import app.repository.FlightRepository;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.test.context.ActiveProfiles;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.List;

import static org.assertj.core.api.Assertions.assertThat;

@ActiveProfiles("test")
@SpringBootTest
@Transactional
class FlightStewardsIntegrationTest {

    @Autowired
    private FlightRepository flightRepository;

    @Test
    void stewardCanWorkOnSeveralFlights() {
        flightRepository.saveAndFlush(flightWithSteward("X1"));
        flightRepository.saveAndFlush(flightWithSteward("X2"));

        assertThat(flightRepository.findFlightsByStewardId(77L)).hasSize(2);
    }

    private static Flight flightWithSteward(String code) {
        var departure = LocalDateTime.of(2030, 1, 1, 8, 0);
        return Flight.builder().flightCode(code).departureAirportId(1L).arrivalAirportId(2L).planeId(1L)
                .departureTime(departure).arrivalTime(departure.plusHours(2))
                .price(1).availableSeats(1).totalSeats(1)
                .stewardsIds(new ArrayList<>(List.of(77L))).build();
    }
}

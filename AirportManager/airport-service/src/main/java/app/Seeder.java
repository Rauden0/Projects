package app;

import app.airplane.entity.Airplane;
import app.airplane.entity.AirplaneType;
import app.airplane.repository.AirplaneRepository;
import app.airport.entity.Airport;
import app.airport.repository.AirportRepository;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.CommandLineRunner;
import org.springframework.stereotype.Component;

import java.util.List;

@Component
public class Seeder implements CommandLineRunner {
    private final AirportRepository airportRepository;
    private final AirplaneRepository airplaneRepository;


    public Seeder(AirportRepository repository, AirplaneRepository airplaneRepository) {
        this.airportRepository = repository;
        this.airplaneRepository = airplaneRepository;
    }
    @Value("${seedData}")
    private boolean seedData;

    @Override
    public void run(String... args) {
        if (airportRepository.count() == 0 && seedData ) {
            Airport airportA = Airport.builder()
                    .name("JFK")
                    .capacity(80)
                    .city("New York")
                    .country("United States")
                    .build();

            Airport airportB = Airport.builder()
                    .name("LAX")
                    .capacity(32)
                    .city("San Francisco")
                    .country("United States")
                    .build();

            Airport airportC = Airport.builder()
                    .name("BEL")
                    .capacity(61)
                    .city("Washington DC")
                    .country("United States")
                    .build();

            Airport airportD = Airport.builder()
                    .name("ORD")
                    .capacity(74)
                    .city("Chicago")
                    .country("United States")
                    .build();

            airportRepository.saveAll(List.of(airportA, airportB, airportC, airportD));
        }
        if (airplaneRepository.count() == 0 && seedData) {
            Airplane boeing = Airplane.builder()
                    .name("Boeing 737")
                    .type(AirplaneType.COMMERCIAL)
                    .capacity(100)
                    .maximumTravelDistance(3000)
                    .build();

            Airplane airbus = Airplane.builder()
                    .name("Airbus A320")
                    .type(AirplaneType.COMMERCIAL)
                    .capacity(120)
                    .maximumTravelDistance(3200)
                    .build();

            Airplane embraer = Airplane.builder()
                    .name("Embraer E190")
                    .type(AirplaneType.REGIONAL)
                    .capacity(90)
                    .maximumTravelDistance(2800)
                    .build();

            Airplane dreamliner = Airplane.builder()
                    .name("Boeing 787")
                    .type(AirplaneType.COMMERCIAL)
                    .capacity(100)
                    .maximumTravelDistance(13500)
                    .build();

            Airplane neo = Airplane.builder()
                    .name("Airbus A321neo")
                    .type(AirplaneType.COMMERCIAL)
                    .capacity(100)
                    .maximumTravelDistance(7400)
                    .build();

            Airplane bombardier = Airplane.builder()
                    .name("Bombardier CRJ1000")
                    .type(AirplaneType.REGIONAL)
                    .capacity(100)
                    .maximumTravelDistance(3000)
                    .build();

            // The seeded flights of flight-service use the airports 1 to 4 and the airplanes 1 to 6.
            airplaneRepository.saveAll(List.of(boeing, airbus, embraer, dreamliner, neo, bombardier));
        }

    }
}

package app.airport.repository;

import app.airport.entity.Airport;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;
import org.springframework.stereotype.Repository;

@Repository
public interface AirportRepository extends JpaRepository<Airport, Long> {
    boolean existsByName(String name);

    @Query("SELECT COUNT(a) > 0 FROM Airport a WHERE a.name = :name AND a.id <> :currentAirportId")
    boolean existsOtherWithName(@Param("currentAirportId") Long currentAirportId, @Param("name") String name);
}

package app.airport.dto;

import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import lombok.Data;

@Data
public class AirportUpdateDTO {
    @NotNull
    private Long id;
    private String country;
    private String city;
    private String name;
    @Positive
    private Integer capacity;
}

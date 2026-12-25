'use client'

import FormatDropdown from "@/app/components/FormatDropdown";
import { Input, Textarea } from "@nextui-org/input";
import { Button } from "@nextui-org/button";
import { FormEvent, useState } from "react";
import { createTournament } from "@/app/api/server/tournaments";
import { DateValue, RangeCalendar } from "@nextui-org/calendar";
import { getLocalTimeZone, today } from "@internationalized/date";
import { useUser } from "@auth0/nextjs-auth0/client";
import { useRouter } from "next/navigation";


const toIsoDate = (date: DateValue) => new Date(date.toString()).toISOString();

export default function Home() {
    const { user, isLoading } = useUser();
    const router = useRouter()

    const [error, setError] = useState<string | null>(null)
    const [isSaving, setIsSaving] = useState(false)

    const [formData, setFormData] = useState({
        title: "",
        capacity: "",
        format: "",
        description: "",
        startDate: toIsoDate(today(getLocalTimeZone())),
        endDate: toIsoDate(today(getLocalTimeZone()).add({ weeks: 1 })),
    });

    const handleChange = (e: { target: { name: string; value: string; }; }) => {
        const { name, value } = e.target;
        setFormData((prevFormData) => ({
            ...prevFormData, [name]: value
        }));
    };

    const handleFormatChange = (format: string) => {
        setFormData((prevFormData) => ({
            ...prevFormData, format: format
        }));
    };

    const handleDateChange = (date: { start: DateValue, end: DateValue }) => {
        setFormData((prevFormData) => ({
            ...prevFormData,
            startDate: toIsoDate(date.start),
            endDate: toIsoDate(date.end)
        }));
    };

    const handleSubmit = async (e: FormEvent) => {
        e.preventDefault();

        setIsSaving(true);
        const failure = await createTournament(formData);
        setIsSaving(false);
        setError(failure);
        if (!failure) {
            router.push("/tournaments");
            router.refresh();
        }
    };

    return (
            !isLoading && user && (
                    <form className="flex flex-col p-[15px] items-center justify-between h-full gap-[15px]"
                          onSubmit={handleSubmit}>
                        <Input
                                label="Title"
                                name="title"
                                placeholder="Super cool tournament name"
                                type="text"
                                onChange={handleChange}
                        />
                        <Input
                                label="Capacity"
                                name="capacity"
                                placeholder="8"
                                min={2}
                                max={32}
                                type="number"
                                onChange={handleChange}
                        />
                        <FormatDropdown onFormatChange={handleFormatChange}/>
                        <Textarea
                                maxRows={3}
                                label="Description"
                                name="description"
                                placeholder="Tell us about this Tournament!"
                                onChange={handleChange}
                        />

                        <div className="flex gap-x-4">
                            <RangeCalendar
                                    aria-label="Date (Uncontrolled)"
                                    minValue={today(getLocalTimeZone())}
                                    defaultValue={{
                                        start: today(getLocalTimeZone()),
                                        end: today(getLocalTimeZone()).add({ weeks: 1 }),
                                    }}
                                    onChange={handleDateChange}
                            />
                        </div>

                        {error && <p className="text-danger">{error}</p>}
                        <Button type="submit" color="success" isLoading={isSaving}>
                            Submit
                        </Button>
                    </form>
            )
    );
}

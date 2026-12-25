import { TournamentList } from "@/app/components/TournamentList";
import { fetchAllTournaments } from "@/app/api/server/tournaments";

export const dynamic = "force-dynamic";

export default async function Home() {

    const tournaments = await fetchAllTournaments();


    return (
            <>
                <TournamentList managed={[]} followed={tournaments} attended={[]}/>
            </>
    );
}

"use client"

import { Button } from "@nextui-org/button";
import { Input, Textarea } from "@nextui-org/input";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { patchCurrentUser } from "@/app/api/server/user";
import { UserData } from "@/app/api/server/types";

interface EditSubmitProps {
    user: UserData;
}


export function EditSubmit({ user }: EditSubmitProps) {
    const router = useRouter()
    const [error, setError] = useState<string | null>(null)

    const onSubmit = async (data: FormData) => {
        const failure = await patchCurrentUser(data);
        setError(failure);
        if (!failure) {
            router.replace(`/user/detail/${encodeURIComponent(user.sub)}`);
            router.refresh();
        }
    }

    return (
            <>
                <form className={"flex flex-col p-[15px] items-center justify-between h-full gap-[15px]"}
                      action={onSubmit}>
                    <Input label="Nickname" name={"nickname"} defaultValue={user.nickname} isRequired type="text"/>
                    <Textarea label="Description" name={"description"} defaultValue={user.description ?? ""}
                              type="text"/>
                    {error && <p className={"text-danger"}>{error}</p>}
                    <Button type={"submit"} color={"success"} isLoading={false}>Submit</Button>
                </form>
            </>
    )
}

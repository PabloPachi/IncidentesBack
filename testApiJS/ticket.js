


async function GetTickets() {
    
    try {
        const response = await fetch("http://localhost:5272/api/tickets",{
            method : 'GET',
            headers:{
                'Content-Type': 'Application/json',
                'Authorization' : `Bearer ${process.env.PSEP_TOKEN}`
            }
        })
        console.log(await response)
        console.log(await response.json())
    }
    catch(error){
        console.log(error)
    }
}

GetTickets()


async function LoginTest(){

    try {
        const payload = {
            email : "psep.carlos@gmail.com",
            password: "contraseña"
        }
        const response = await fetch("http://localhost:5130/api/auth/login",{
            method : 'POST',
            headers : {
                'Content-Type' : 'application/json'
            },
            body : JSON.stringify(payload)
        })

        if(!response.ok)
            throw new Error(" no se pudo iniciar session",response.status);
        console.log(await response.json())
    }
    catch(error) {
        console.log(error)
    }
}

LoginTest()
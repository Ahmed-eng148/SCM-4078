pipeline {
    agent any

    options {
        timestamps()
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore & Build Capacity') {
            steps {
                sh 'dotnet restore src/ServiceB.Capacity/ServiceB.Capacity.csproj'
                sh 'dotnet build src/ServiceB.Capacity/ServiceB.Capacity.csproj -c Release --no-restore'
            }
        }

        stage('Restore & Build Booking') {
            steps {
                sh 'dotnet restore src/ServiceA.Booking/ServiceA.Booking.csproj'
                sh 'dotnet build src/ServiceA.Booking/ServiceA.Booking.csproj -c Release --no-restore'
            }
        }
    }
}

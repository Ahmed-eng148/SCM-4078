pipeline {
    agent any

    options {
        timestamps()
    }

    environment {
        IMAGE_TAG  = "${env.BUILD_NUMBER ?: 'v1'}"
        K8S_NS     = "scm-4078"
        KUBECONFIG = 'C:\\ProgramData\\Jenkins\\.kube\\config'
    }

    stages {
        stage('Checkout') {
            steps {
                checkout scm
            }
        }

        stage('Restore & Build Services') {
            steps {
                bat 'dotnet restore src/ServiceB.Capacity/ServiceB.Capacity.csproj'
                bat 'dotnet build src/ServiceB.Capacity/ServiceB.Capacity.csproj -c Release --no-restore'
                bat 'dotnet restore src/ServiceA.Booking/ServiceA.Booking.csproj'
                bat 'dotnet build src/ServiceA.Booking/ServiceA.Booking.csproj -c Release --no-restore'
            }
        }

        stage('Build Docker Images') {
            steps {
                bat "docker build -t scm-4078/serviceb-capacity:${IMAGE_TAG} -f src/ServiceB.Capacity/Dockerfile ."
                bat "docker build -t scm-4078/servicea-booking:${IMAGE_TAG} -f src/ServiceA.Booking/Dockerfile ."
            }
        }

        stage('Deploy to Kubernetes') {
            steps {
                bat 'kubectl --kubeconfig="%KUBECONFIG%" apply -f k8s/scm-4078.yaml'
                bat "kubectl --kubeconfig=\"%KUBECONFIG%\" -n ${K8S_NS} rollout status deployment/serviceb-capacity --timeout=120s"
                bat "kubectl --kubeconfig=\"%KUBECONFIG%\" -n ${K8S_NS} rollout status deployment/servicea-booking --timeout=120s"
            }
        }
    }

    post {
        always {
            archiveArtifacts artifacts: 'evidence/**/*', allowEmptyArchive: true
        }
    }
}